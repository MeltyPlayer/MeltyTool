using System.Numerics;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniformArray<Matrix4x4> GetUniformMat4s(
      string name,
      int length)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        (program, loc) => new Mat4sShaderUniform(program, loc, length));

  private sealed class Mat4sShaderUniform(
      CachedShaderProgram cachedProgram,
      int location,
      int length)
      : BShaderUniform(cachedProgram, location), IShaderUniformArray<Matrix4x4> {
    private readonly bool[] hasValue_ = new bool[length];
    private readonly Matrix4x4[] value_ = new Matrix4x4[length];

    public void SetAndMarkDirty(int index, in Matrix4x4 value) {
        this.value_[index] = value;
        this.hasValue_[index] = true;
        this.MarkDirty();
      }

    public void SetAndMaybeMarkDirty(int index, in Matrix4x4 value) {
        if (!this.IsDirty &&
            this.hasValue_[index] &&
            this.value_[index].Equals(value)) {
          return;
        }

        if (!this.hasValue_[index] || !this.value_[index].Equals(value)) {
          this.MarkDirty();
        }

        this.value_[index] = value;
        this.hasValue_[index] = true;
      }

    protected override unsafe void PassValueToProgram() {
        fixed (Matrix4x4* mat = this.value_) {
          GL.UniformMatrix4(this.Location,
                            this.value_.Length,
                            false,
                            (float*) mat);
        }
      }
  }
}