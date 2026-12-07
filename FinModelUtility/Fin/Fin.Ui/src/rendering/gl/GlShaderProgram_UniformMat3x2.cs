using System.Numerics;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<Matrix3x2> GetUniformMat3x2(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new Mat3x2ShaderUniform(program, loc));

  private sealed class Mat3x2ShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<Matrix3x2>(cachedProgram, location) {
    protected override unsafe void PassValueToProgram() {
      fixed (float* ptr = &this.value_.M11) {
        GL.UniformMatrix3x2(this.Location, 1, false, ptr);
      }
    }
  }
}