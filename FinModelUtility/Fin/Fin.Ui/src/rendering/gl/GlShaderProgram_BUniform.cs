namespace fin.ui.rendering.gl;

public partial class GlShaderProgram {
  private abstract class BShaderUniform(
      CachedShaderProgram cachedProgram,
      int location) : IShaderUniform {
    protected int Location => location;
    public bool IsValid => location != UNDEFINED_ID;

    protected bool IsDirty { get; private set; }

    public void PassValueToProgramIfDirty() {
      if (this.IsDirty) {
        this.IsDirty = false;
        this.PassValueToProgram();
      }
    }

    protected void MarkDirty() {
      if (!this.IsDirty && this.IsValid) {
        this.IsDirty = true;
        cachedProgram.DirtyUniforms.Add(this);
      }
    }

    protected abstract void PassValueToProgram();
  }

  private abstract class BValueShaderUniform<T>(
      CachedShaderProgram cachedProgram,
      int location)
      : BShaderUniform(cachedProgram, location), IShaderUniform<T> {
    private bool hasValue_;
    protected T value_ = default!;

    public void SetAndMarkDirty(in T value) {
      this.value_ = value;
      this.hasValue_ = true;
      this.MarkDirty();
    }

    public void SetAndMaybeMarkDirty(in T value) {
      if (this.hasValue_ &&
          EqualityComparer<T>.Default.Equals(this.value_, value)) {
        return;
      }

      this.value_ = value;
      this.hasValue_ = true;
      this.MarkDirty();
    }
  }
}