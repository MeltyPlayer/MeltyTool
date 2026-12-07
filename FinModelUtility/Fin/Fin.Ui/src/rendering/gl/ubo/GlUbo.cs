using fin.ui.rendering.gl.buffers;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl.ubo;

public sealed class GlUbo : IDisposable {
  private readonly int bindingIndex_;
  private readonly IFixedSizeMutableGlBuffer impl_;
  private bool isDisposed_;

  public GlUbo(int bufferSize, int bindingIndex) {
    this.bindingIndex_ = bindingIndex;
    this.impl_ = GlBuffer.CreateFixedSizeMutableBuffer(
        BufferTarget.UniformBuffer,
        bufferSize);
  }

  ~GlUbo() => this.ReleaseUnmanagedResources_();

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

  public void UpdateDataIfChanged(ReadOnlySpan<byte> newData) {
    newData.CopyTo(this.impl_.CpuBuffer);
    this.impl_.FlushToGpu();
  }

  public void UpdateData(ReadOnlySpan<byte> newData)
    => this.UpdateDataIfChanged(newData);

  public void Bind() => GlUtil.BindUboBufferBase(this.bindingIndex_, this.impl_);
}