using fin.ui.rendering.gl.buffers;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl.ssbo;

public sealed class GlSsbo : IDisposable {
  private readonly int bindingIndex_;
  private readonly IFixedSizeMutableGlBuffer impl_;
  private bool isDisposed_;

  public GlSsbo(int bufferSize, int bindingIndex) {
    this.bindingIndex_ = bindingIndex;
    this.impl_ = GlBuffer.CreateFixedSizeMutableBuffer(
        BufferTarget.ShaderStorageBuffer,
        bufferSize);
  }

  ~GlSsbo() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    this.impl_.Dispose();
  }

  public Span<byte> Buffer => this.impl_.CpuBuffer;
  public void Flush() => this.impl_.FlushToGpu();

  public void Bind() {
    GlUtil.BindSsboBufferBase(this.bindingIndex_, this.impl_);
  }
}