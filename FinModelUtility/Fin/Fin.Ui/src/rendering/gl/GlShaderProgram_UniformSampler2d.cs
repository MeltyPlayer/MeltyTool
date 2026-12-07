using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public ISamplerShaderUniform GetUniformSampler2d(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new Sampler2dShaderUniform(program, loc));

  private sealed class Sampler2dShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BShaderUniform(cachedProgram, location), ISamplerShaderUniform {
    private enum SamplerMode {
      UNDEFINED,
      HANDLE,
      TEXTURE_INDEX,
    }

    private SamplerMode mode_;
    private long handle_;
    private int textureIndex_;

    public void SetHandle(long handle) {
      if (this.mode_ == SamplerMode.HANDLE && this.handle_ == handle) {
        return;
      }

      this.mode_ = SamplerMode.HANDLE;
      this.handle_ = handle;
      this.MarkDirty();
    }

    public void SetTextureIndex(int textureIndex) {
      if (this.mode_ == SamplerMode.TEXTURE_INDEX &&
          this.textureIndex_ == textureIndex) {
        return;
      }

      this.mode_ = SamplerMode.TEXTURE_INDEX;
      this.textureIndex_ = textureIndex;
      this.MarkDirty();
    }

    protected override void PassValueToProgram() {
      switch (this.mode_) {
        case SamplerMode.HANDLE: {
          GL.Arb.UniformHandle(this.Location, this.handle_);
          break;
        }
        case SamplerMode.TEXTURE_INDEX: {
          GL.Uniform1(this.Location, this.textureIndex_);
          break;
        }
      }
    }
  }
}