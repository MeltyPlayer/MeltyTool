using System.Drawing;

using fin.math.floats;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial record GlState {
  // Matches OpenGL's initial clear color (0, 0, 0, 0). ClearDepth stays NaN so
  // ResetClearColorAndClearDepth always applies reversed-depth clearing too.
  public Color ClearColor { get; set; } = Color.FromArgb(0, 0, 0, 0);
  public float ClearDepth { get; set; } = float.NaN;
}

public static partial class GlUtil {
  public static void ClearColorAndDepth() {
    ResetDepth();
    GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
  }

  public static void ResetClearColorAndClearDepth() {
    SetClearColor(Color.FromArgb(51, 128, 179));
    SetClearDepth(1.0f);

    if (OpenGlFeatureService.UseReversedDepthBuffer) {
      GL.ClipControl(ClipOrigin.LowerLeft, ClipDepthMode.ZeroToOne);
    }
  }

  public static void SetClearColor(Color color) {
    if (currentState_.ClearColor == color) {
      return;
    }

    currentState_.ClearColor = color;
    GL.ClearColor(color);
  }

  public static void SetClearDepth(float depth) {
    if (currentState_.ClearDepth.IsRoughly(depth)) {
      return;
    }

    currentState_.ClearDepth = depth;
    GL.ClearDepth(
        !OpenGlFeatureService.UseReversedDepthBuffer ? depth : 1 - depth);
  }
}