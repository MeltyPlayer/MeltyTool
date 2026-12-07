using System.Drawing;

using fin.math.floats;

using OpenTK.Graphics.OpenGL4;


namespace fin.ui.rendering.gl;

public partial record GlState {
  public Color ClearColor { get; set; }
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

    if (GlConstants.USE_REVERSED_DEPTH_BUFFER) {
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
        !GlConstants.USE_REVERSED_DEPTH_BUFFER ? depth : 1 - depth);
  }
}