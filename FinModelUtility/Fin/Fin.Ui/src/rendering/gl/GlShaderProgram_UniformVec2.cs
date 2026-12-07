using System.Numerics;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<Vector2> GetUniformVec2(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new Vec2ShaderUniform(program, loc));

  private sealed class Vec2ShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<Vector2>(cachedProgram, location) {
    protected override unsafe void PassValueToProgram() {
      fixed (float* ptr = &this.value_.X) {
        GL.Uniform2(this.Location, 1, ptr);
      }
    }
  }
}