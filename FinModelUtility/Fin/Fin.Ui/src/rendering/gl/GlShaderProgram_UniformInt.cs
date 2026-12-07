using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<int> GetUniformInt(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new IntShaderUniform(program, loc));

  private sealed class IntShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<int>(cachedProgram, location) {
    protected override void PassValueToProgram()
      => GL.Uniform1(this.Location, this.value_);
  }
}