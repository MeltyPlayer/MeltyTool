using OpenTK.Graphics.OpenGL4;

using readOnly;

namespace fin.ui.rendering.gl.buffers;

[GenerateReadOnly]
public partial interface IGlBuffer : IDisposable {
  int Id { get; }
  BufferTarget Target { get; }

  int GpuRangeOffset { get; }
  int GpuRangeLength { get; }
}

public interface IFixedSizeMutableGlBuffer : IGlBuffer {
  Span<byte> CpuBuffer { get; }
  void FlushToGpu();
}

public static partial class GlBuffer {
  public static IGlBuffer CreateStaticBuffer(
      BufferTarget target,
      ReadOnlySpan<byte> data)
    => new StaticGlBufferImpl(target, data);

  public static IFixedSizeMutableGlBuffer CreateFixedSizeMutableBuffer(
      BufferTarget target,
      int size)
    => OpenGlFeatureService.SupportsNamedBufferStorage
        ? new ModernFixedSizeMutableGlBufferImpl(target, size)
        : new LegacyFixedSizeMutableGlBufferImpl(target, size);

  private closed class BGlBufferImpl(BufferTarget target) : IGlBuffer {
    private readonly GlState? ownerState_ = GlUtil.CurrentState;
    private bool isDisposed_;

    public abstract int Id { get; }
    public BufferTarget Target => target;

    public abstract int GpuRangeOffset { get; }
    public abstract int GpuRangeLength { get; }

    ~BGlBufferImpl() => this.ReleaseUnmanagedResources_();

    public void Dispose() {
      this.ReleaseUnmanagedResources_();
      GC.SuppressFinalize(this);
    }

    private void ReleaseUnmanagedResources_() {
      if (this.isDisposed_) {
        return;
      }

      this.isDisposed_ = true;
      var id = this.Id;
      var deferredDisposeImpl = this.CreateDeferredDisposeImpl();
      GlUtil.RunOrEnqueueGlDeletion(this.ownerState_, () => {
        deferredDisposeImpl?.Invoke();
        GlUtil.OnBufferDeleted(id);
        GL.DeleteBuffer(id);
      });
    }

    protected virtual Action? CreateDeferredDisposeImpl() => null;
  }

  private sealed class StaticGlBufferImpl : BGlBufferImpl {
    public override int Id { get; }

    public override int GpuRangeOffset { get; }
    public override int GpuRangeLength { get; }

    public unsafe StaticGlBufferImpl(BufferTarget target,
                                     ReadOnlySpan<byte> data) : base(target) {
      this.GpuRangeOffset = 0;
      this.GpuRangeLength = data.Length;

      fixed (byte* ptr = &data[0]) {
        if (OpenGlFeatureService.SupportsNamedBufferStorage) {
          GL.CreateBuffers(1, out int id);
          this.Id = id;
          GL.NamedBufferStorage(
              id,
              data.Length,
              (nint) ptr,
              BufferStorageFlags.None);
        } else {
          var id = this.Id = GL.GenBuffer();
          GL.BindBuffer(target, id);
          GL.BufferData(
              target,
              data.Length,
              (nint) ptr,
              BufferUsageHint.StaticDraw);
        }
      }
    }
  }

  private class LegacyFixedSizeMutableGlBufferImpl
      : BGlBufferImpl, IFixedSizeMutableGlBuffer {
    private readonly byte[] previousData_;
    private readonly byte[] buffer_;
    private readonly int allocSize_;
    private bool hasWritten_;

    public override int Id { get; }

    public override int GpuRangeOffset { get; }
    public override int GpuRangeLength { get; }

    public LegacyFixedSizeMutableGlBufferImpl(
        BufferTarget target,
        int size) : base(target) {
      this.GpuRangeOffset = 0;
      this.GpuRangeLength = size;
      this.allocSize_ = Math.Max(size, 1);

      var id = this.Id = GL.GenBuffer();
      this.previousData_ = new byte[size];
      this.buffer_ = new byte[size];

      this.BindBuffer_(id);
      GL.BufferData(target,
                    this.allocSize_,
                    IntPtr.Zero,
                    BufferUsageHint.StreamDraw);
      this.ResetBuffer_();
    }

    public Span<byte> CpuBuffer => this.buffer_;

    public void FlushToGpu() {
      if (this.hasWritten_ && this.previousData_.SequenceEqual(this.buffer_)) {
        return;
      }

      this.hasWritten_ = true;
      this.buffer_.CopyTo(this.previousData_);

      this.BindBuffer_(this.Id);
      GL.BufferData(this.Target,
                    this.allocSize_,
                    IntPtr.Zero,
                    BufferUsageHint.StreamDraw);
      if (this.buffer_.Length > 0) {
        GL.BufferSubData(
            this.Target,
            0,
            this.buffer_.Length,
            this.buffer_);
      }
      this.ResetBuffer_();
    }

    private void BindBuffer_(int id) {
      if (this.Target == BufferTarget.UniformBuffer) {
        GlUtil.BindUboData(id);
      } else {
        GL.BindBuffer(this.Target, id);
      }
    }

    private void ResetBuffer_() {
      if (this.Target == BufferTarget.UniformBuffer) {
        GlUtil.ResetUboData();
      }
    }
  }
}