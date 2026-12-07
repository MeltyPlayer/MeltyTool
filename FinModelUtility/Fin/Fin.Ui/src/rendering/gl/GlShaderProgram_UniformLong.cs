using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  public IShaderUniform<long> GetUniformLong(string name)
    => this.cachedShaderProgram_.GetOrAddUniform(
        name,
        static (program, loc) => new LongShaderUniform(program, loc));

  private sealed class LongShaderUniform(
      CachedShaderProgram cachedProgram,
      int location)
      : BValueShaderUniform<long>(cachedProgram, location) {
    protected override void PassValueToProgram()
      => GL.Arb.Uniform1(this.Location, this.value_);
  }
}