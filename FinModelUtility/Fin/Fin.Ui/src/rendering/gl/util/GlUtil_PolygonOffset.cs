using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial record GlState {
  public bool IsDecal { get; set; }
}

public static partial class GlUtil {
  public static void ResetPolygonOffset() => SetPolygonOffset(false);

  public static void SetPolygonOffset(bool isDecal) {
    if (currentState_.IsDecal == isDecal) {
      return;
    }

    currentState_.IsDecal = isDecal;

    if (isDecal) {
      GL.Enable(EnableCap.PolygonOffsetFill);
      if (OpenGlFeatureService.UseReversedDepthBuffer) {
        GL.PolygonOffset(1f, 4f);
      } else {
        GL.PolygonOffset(-1f, -4f);
      }
    } else {
      GL.Disable(EnableCap.PolygonOffsetFill);
    }
  }
}

