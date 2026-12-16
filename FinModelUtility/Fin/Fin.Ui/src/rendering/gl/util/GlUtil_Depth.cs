using fin.model;
using fin.util.enums;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial record GlState {
  // Matches OpenGL's initial state: depth testing disabled, depth writes enabled,
  // and depth func LESS.
  public (DepthMode, DepthCompareType) DepthModeAndCompareType { get; set; }
    = (DepthMode.WRITE_ONLY, DepthCompareType.Less);
}

public static partial class GlUtil {
  public static bool DisableChangingDepth { get; set; }

  public static void ResetDepth()
    => SetDepth((DepthMode.READ | DepthMode.WRITE), DepthCompareType.LEqual);

  public static bool SetDepth(DepthMode depthMode)
    => SetDepth(depthMode,
                depthMode == DepthMode.NONE
                    ? DepthCompareType.Always
                    : DepthCompareType.LEqual);

  public static bool SetDepth(
      DepthMode depthMode,
      DepthCompareType depthCompareType) {
    if (DisableChangingDepth) {
      return false;
    }

    if (currentState_.DepthModeAndCompareType ==
        (depthMode, depthCompareType)) {
      return false;
    }

    currentState_.DepthModeAndCompareType
        = (depthMode, depthCompareType);

    if (depthMode.CheckFlag(DepthMode.READ) &&
        depthCompareType != DepthCompareType.Always) {
      GL.Enable(EnableCap.DepthTest);
      GL.DepthFunc(ConvertFinDepthCompareTypeToGl_(depthCompareType));
    } else {
      GL.Disable(EnableCap.DepthTest);
    }

    GL.DepthMask(depthMode.CheckFlag(DepthMode.WRITE));

    return true;
  }

  private static DepthFunction ConvertFinDepthCompareTypeToGl_(
      DepthCompareType finDepthCompareType)
    => !OpenGlFeatureService.UseReversedDepthBuffer
        ? finDepthCompareType switch {
            DepthCompareType.LEqual  => DepthFunction.Lequal,
            DepthCompareType.Less    => DepthFunction.Less,
            DepthCompareType.Equal   => DepthFunction.Equal,
            DepthCompareType.Greater => DepthFunction.Greater,
            DepthCompareType.NEqual  => DepthFunction.Notequal,
            DepthCompareType.GEqual  => DepthFunction.Gequal,
            DepthCompareType.Always  => DepthFunction.Always,
            DepthCompareType.Never   => DepthFunction.Never,
            _ => throw new ArgumentOutOfRangeException(
                nameof(finDepthCompareType),
                finDepthCompareType,
                null)
        }
        : finDepthCompareType switch {
            DepthCompareType.LEqual  => DepthFunction.Gequal,
            DepthCompareType.Less    => DepthFunction.Greater,
            DepthCompareType.Equal   => DepthFunction.Equal,
            DepthCompareType.Greater => DepthFunction.Less,
            DepthCompareType.NEqual  => DepthFunction.Notequal,
            DepthCompareType.GEqual  => DepthFunction.Lequal,
            DepthCompareType.Always  => DepthFunction.Always,
            DepthCompareType.Never   => DepthFunction.Never,
            _ => throw new ArgumentOutOfRangeException(
                nameof(finDepthCompareType),
                finDepthCompareType,
                null)
        };
}