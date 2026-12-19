using System.Collections.Generic;

using fin.util.types;

namespace fin.ui.rendering.gl;

[IocCandiate]
public static class OpenGlFeatureService {
  public static bool SupportsBindlessTextures { get; set; }
  public static bool SupportsNamedBufferStorage { get; set; }
  public static bool SupportsSsbos { get; set; }
  public static bool SupportsClipControl { get; set; }
  public static bool SupportsS3tc { get; set; }
  public static int MaxUniformBlockSize { get; set; } = 16384;

  public static string Vendor { get; set; } = string.Empty;
  public static string Renderer { get; set; } = string.Empty;
  public static string VersionString { get; set; } = string.Empty;
  public static string DriverSignature { get; set; } = string.Empty;
  public static string DriverKey { get; set; } = string.Empty;
  public static bool SupportsProgramBinary { get; set; }
  public static IReadOnlySet<int> SupportedProgramBinaryFormats { get; set; } =
      new HashSet<int>();

  public static bool UseReversedDepthBuffer
    => GlConstants.USE_REVERSED_DEPTH_BUFFER && SupportsClipControl;

  public static void Reset() {
    SupportsBindlessTextures = false;
    SupportsNamedBufferStorage = false;
    SupportsSsbos = false;
    SupportsClipControl = false;
    SupportsS3tc = false;
    MaxUniformBlockSize = 16384;
    Vendor = string.Empty;
    Renderer = string.Empty;
    VersionString = string.Empty;
    DriverSignature = string.Empty;
    DriverKey = string.Empty;
    SupportsProgramBinary = false;
    SupportedProgramBinaryFormats = new HashSet<int>();
  }

  public static bool ShouldUseSsboForModelMatrices(int boneCount) {
    var requiredUniformBufferSize = (1 + (1 + boneCount)) * 16 * sizeof(float);
    return SupportsSsbos &&
           requiredUniformBufferSize > MaxUniformBlockSize;
  }
}