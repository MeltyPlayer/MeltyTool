using System.Numerics;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<Matrix4x4> GetUniformMat4(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new Mat4ShaderUniform(program, loc));

  private sealed class Mat4ShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<Matrix4x4>(cachedProgram, location) {
    protected override unsafe void PassValueToProgram() {
      fixed (float* ptr = &this.value_.M11) {
        GL.UniformMatrix4(this.Location, 1, false, ptr);
      }
    }
  }
}