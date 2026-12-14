using fin.util.types;

namespace fin.ui.rendering.gl;

[IocCandiate]
public static class OpenGlFeatureService {
  public static bool SupportsBindlessTextures { get; set; }
  public static bool SupportsNamedBufferStorage { get; set; }
  public static bool SupportsSsbos { get; set; }
  public static bool SupportsClipControl { get; set; }
  public static int MaxUniformBlockSize { get; set; } = 16384;

  public static bool UseReversedDepthBuffer
    => GlConstants.USE_REVERSED_DEPTH_BUFFER && SupportsClipControl;

  public static void Reset() {
    SupportsBindlessTextures = false;
    SupportsNamedBufferStorage = false;
    SupportsSsbos = false;
    SupportsClipControl = false;
    MaxUniformBlockSize = 16384;
  }

  public static bool ShouldUseSsboForModelMatrices(int boneCount) {
    var requiredUniformBufferSize = (1 + (1 + boneCount)) * 16 * sizeof(float);
    return SupportsSsbos &&
           requiredUniformBufferSize > MaxUniformBlockSize;
  }
}