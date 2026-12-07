using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<float> GetUniformFloat(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new FloatShaderUniform(program, loc));

  private sealed class FloatShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<float>(cachedProgram, location) {
    protected override void PassValueToProgram()
      => GL.Uniform1(this.Location, this.value_);
  }
}