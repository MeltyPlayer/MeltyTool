using System.Numerics;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<Vector3> GetUniformVec3(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new Vec3ShaderUniform(program, loc));

  private sealed class Vec3ShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<Vector3>(cachedProgram, location) {
    protected override unsafe void PassValueToProgram() {
      fixed (float* ptr = &this.value_.X) {
        GL.Uniform3(this.Location, 1, ptr);
      }
    }
  }
}