using System.Numerics;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<Vector4> GetUniformVec4(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new Vec4ShaderUniform(program, loc));

  private sealed class Vec4ShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<Vector4>(cachedProgram, location) {
    protected override unsafe void PassValueToProgram() {
      fixed (float* ptr = &this.value_.X) {
        GL.Uniform4(this.Location, 1, ptr);
      }
    }
  }
}