using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial record GlState {
  public int CurrentVaoId { get; set; }
}

public static partial class GlUtil {
  public static void ResetVao() => BindVao(0);

  public static void BindVao(int vaoId) {
    if (currentState_.CurrentVaoId == vaoId) {
      return;
    }

    // EBO binding is stored per-VAO in OpenGL, so switching VAOs invalidates the cached EBO.
    currentState_.CurrentEboId = -1;
    GL.BindVertexArray(currentState_.CurrentVaoId = vaoId);
  }

  public static void OnVaoDeleted(int vaoId) {
    if (currentState_?.CurrentVaoId == vaoId) {
      currentState_.CurrentVaoId = 0;
      currentState_.CurrentEboId = -1;
    }
  }
}