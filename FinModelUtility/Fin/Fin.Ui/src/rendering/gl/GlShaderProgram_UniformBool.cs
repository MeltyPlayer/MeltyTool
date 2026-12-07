using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<bool> GetUniformBool(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new BoolShaderUniform(program, loc));

  private sealed class BoolShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<bool>(cachedProgram, location) {
    protected override void PassValueToProgram()
      => GL.Uniform1(this.Location, this.value_ ? 1 : 0);
  }
}