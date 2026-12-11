// Copied and adapted from https://github.com/AvaloniaUI/Avalonia/blob/release/11.3.0/samples/GpuInterop/D3DDemo/D3D11Swapchain.cs

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;

using fin.ui.rendering.gl;

using OpenTK.Graphics.OpenGL4;
using OpenTK.Graphics.Wgl;
using OpenTK.Platform.Windows;

using SharpDX.Direct3D11;
using SharpDX.DXGI;

using D3DDevice = SharpDX.Direct3D11.Device;
using DxgiResource = SharpDX.DXGI.Resource;

namespace fin.ui.avalonia.gl;

class D3d11Swapchain {
  protected ICompositionGpuInterop Interop { get; }
  protected CompositionDrawingSurface Target { get; }
  private readonly List<D3D11SwapchainImage> pendingImages_ = [];
  private readonly D3DDevice device_;

  public D3d11Swapchain(
      D3DDevice device,
      ICompositionGpuInterop interop,
      CompositionDrawingSurface target
  ) {
    this.Interop = interop;
    this.Target = target;
    this.device_ = device;
  }

  D3D11SwapchainImage? CleanupAndFindNextImage_(PixelSize size) {
    D3D11SwapchainImage? acquiredFound = null;
    D3D11SwapchainImage? firstFound = null;
    var readyCount = 0;

    for (var c = this.pendingImages_.Count - 1; c > -1; c--) {
      var image = this.pendingImages_[c];
      var ready =
          image.LastPresent == null ||
          image.LastPresent.Status == TaskStatus.RanToCompletion;
      var matches = image.Size == size;
      if (image.LastPresent?.IsFaulted == true || (!matches && ready)) {
        _ = image.DisposeAsync();
        this.pendingImages_.RemoveAt(c);
        continue;
      }

      if (matches && ready) {
        readyCount++;
        if (firstFound == null) {
          firstFound = image;
        } else {
          if (acquiredFound == null && firstFound.TryAcquireMutex()) {
            acquiredFound = firstFound;
          }
          if (acquiredFound == null && image.TryAcquireMutex()) {
            acquiredFound = image;
          }
        }
      }
    }

    // Keep at least one image in flight so the compositor doesn't stall the UI thread.
    if (readyCount < 2) {
      return null;
    }

    if (acquiredFound != null) {
      return acquiredFound;
    }

    // No ready image had an uncontended KeyedMutex; acquire outside GL_LOCK_.
    firstFound!.AcquireMutex();
    return firstFound;
  }

  public void Dispose() {
    foreach (var img in this.pendingImages_) {
      img.ForceDispose();
    }
  }

  public D3D11SwapchainImage RenderLocked(
      IntPtr hDevice,
      PixelSize size,
      Action renderGl) {
    var img = this.CleanupAndFindNextImage_(size);
    if (img != null) {
      this.pendingImages_.Remove(img);
    }

    var acquired = false;
    try {
      GlUtil.RunLockedGl(() => {
        if (img == null) {
          img = new D3D11SwapchainImage(
              hDevice,
              this.device_,
              size,
              this.Interop,
              this.Target);
          img.AcquireMutex();
        }
        acquired = true;

        img.LockGl();
        try {
          renderGl();
        } finally {
          img.UnlockGl();
        }
      });

      img!.Present();
      acquired = false;
      this.pendingImages_.Add(img);
      return img;
    } finally {
      if (acquired && img != null) {
        img.ReleaseUnpresentedMutex();
        this.pendingImages_.Add(img);
      }
    }
  }
}

public sealed class D3D11SwapchainImage {
  public PixelSize Size { get; }
  private readonly ICompositionGpuInterop interop_;
  private readonly CompositionDrawingSurface target_;
  private readonly Texture2D texture_;
  public Texture2D Texture => this.texture_;
  private readonly KeyedMutex mutex_;
  private readonly PlatformHandle platformHandle_;
  private PlatformGraphicsExternalImageProperties properties_;
  private ICompositionImportedGpuImage? imported_;
  public Task? LastPresent { get; private set; }

  private nint[] hCfbs_ = new nint[1];

  private readonly IntPtr hDevice_;
  private readonly int fboId_;
  private readonly int colorTextureId_;
  private readonly int depthRboId_; 

  public D3D11SwapchainImage(
      IntPtr hDevice,
      D3DDevice device,
      PixelSize size,
      ICompositionGpuInterop interop,
      CompositionDrawingSurface target
  ) {
    this.Size = size;
    this.interop_ = interop;
    this.target_ = target;
    this.texture_ = new Texture2D(
        device,
        new Texture2DDescription {
            Format = Format.B8G8R8A8_UNorm,
            Width = size.Width,
            Height = size.Height,
            ArraySize = 1,
            MipLevels = 1,
            SampleDescription
                = new SampleDescription {Count = 1, Quality = 0},
            CpuAccessFlags = CpuAccessFlags.None,
            OptionFlags = ResourceOptionFlags.SharedKeyedmutex,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        }
    );
    this.mutex_ = this.texture_.QueryInterface<KeyedMutex>();
    using (var res = this.texture_.QueryInterface<DxgiResource>()) {
      var handle = res.SharedHandle;
      this.platformHandle_ = new PlatformHandle(
          handle,
          KnownPlatformGraphicsExternalImageHandleTypes
              .D3D11TextureGlobalSharedHandle
      );
    }
    this.properties_ = new PlatformGraphicsExternalImageProperties {
        Width = size.Width,
        Height = size.Height,
        Format = PlatformGraphicsExternalImageFormat.B8G8R8A8UNorm
    };

    this.hDevice_ = hDevice;
    this.fboId_ = GL.GenFramebuffer();
    this.colorTextureId_ = GL.GenTexture();
    this.depthRboId_ = GL.GenRenderbuffer();

    var hCfb = Wgl.DXRegisterObjectNV(
        hDevice,
        this.Texture.NativePointer, // wrong?
        (uint) this.colorTextureId_,
        (int) TextureTarget2d.Texture2D,
        WGL_NV_DX_interop.AccessReadWrite
    );

    if (hCfb == IntPtr.Zero) {
      throw new Exception("DXRegisterObjectNV failed");
    }

    this.hCfbs_[0] = hCfb;

    var lockResult = Wgl.DXLockObjectsNV(hDevice, 1, this.hCfbs_);
    if (!lockResult) {
      throw new Exception($"DXLockObjectsNV failed {GetLastError()}");
    }

    GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, this.depthRboId_);
    GL.RenderbufferStorage(
        RenderbufferTarget.Renderbuffer,
        RenderbufferStorage.DepthComponent32f, // Or Depth24Stencil8 if you need stencil
        size.Width,
        size.Height
    );
    GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);

    GL.BindFramebuffer(FramebufferTarget.Framebuffer, this.fboId_);
    GL.FramebufferTexture2D(
        FramebufferTarget.Framebuffer,
        FramebufferAttachment.ColorAttachment0,
        TextureTarget.Texture2D,
        this.colorTextureId_,
        0
    );
    GL.FramebufferRenderbuffer(
        FramebufferTarget.Framebuffer,
        FramebufferAttachment.DepthAttachment,
        RenderbufferTarget.Renderbuffer,
        this.depthRboId_
    );

    var fbStatus = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
    if (fbStatus != FramebufferErrorCode.FramebufferComplete) {
      throw new Exception($"incomplete framebuffer: {fbStatus}");
    }

    var unlockResult = Wgl.DXUnlockObjectsNV(this.hDevice_, 1, this.hCfbs_);
    if (!unlockResult) {
      throw new Exception($"DXUnlockObjectsNV failed {GetLastError()}");
    }
  }

  private readonly object lock_ = new();

  public bool TryAcquireMutex()
    => this.mutex_.Acquire(0, 0).Code == 0;

  public void AcquireMutex()
    => this.mutex_.Acquire(0, int.MaxValue);

  public void ReleaseUnpresentedMutex()
    => this.mutex_.Release(0);

  public void LockGl() {
    lock (this.lock_) {
      // Needs to lock here to prevent flickering.
      var lockResult = Wgl.DXLockObjectsNV(this.hDevice_, 1, this.hCfbs_);
      if (!lockResult) {
        throw new Exception($"DXLockObjectsNV failed {GetLastError()}");
      }

      GL.BindFramebuffer(FramebufferTarget.Framebuffer, this.fboId_);
    }
  }

  public void UnlockGl() {
    lock (this.lock_) {
      // Needs to unlock here to prevent flickering.
      var unlockResult = Wgl.DXUnlockObjectsNV(this.hDevice_, 1, this.hCfbs_);
      if (!unlockResult) {
        throw new Exception($"DXUnlockObjectsNV failed {GetLastError()}");
      }

      GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }
  }

  public void Present() {
    lock (this.lock_) {
      this.mutex_.Release(1);
      this.imported_ ??= this.interop_.ImportImage(
          this.platformHandle_,
          this.properties_
      );
      this.LastPresent =
          this.target_.UpdateWithKeyedMutexAsync(this.imported_, 1, 0);
    }
  }

  public async ValueTask DisposeAsync() {
    if (this.LastPresent != null) {
      try {
        await this.LastPresent;
      } catch {
        // Ignore
      }
    }

    this.FreeResources_();
  }

  public void ForceDispose() => this.FreeResources_();

  private void FreeResources_() {
    this.mutex_.Dispose();
    this.texture_.Dispose();

    if (this.hCfbs_[0] != 0) {
      Wgl.DXUnregisterObjectNV(this.hDevice_, this.hCfbs_[0]);
    }

    GL.DeleteFramebuffer(this.fboId_);
    GL.DeleteTexture(this.colorTextureId_);
    GL.DeleteRenderbuffer(this.depthRboId_);
  }

  [DllImport("Kernel32.dll")]
  public static extern int GetLastError();
}