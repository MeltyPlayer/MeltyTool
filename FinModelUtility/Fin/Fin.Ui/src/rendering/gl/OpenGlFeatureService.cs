using System.IO.Hashing;
using System.Text;

using fin.util.types;

using OpenTK.Graphics.OpenGL;

namespace fin.ui.rendering.gl;

[IocCandiate]
public static class OpenGlFeatureServiceTester {
  public static void TestForFeatures() {
    var numExtensions = GL.GetInteger(GetPName.NumExtensions);
    var extensions = new HashSet<string>(numExtensions);
    for (int i = 0; i < numExtensions; i++) {
      var extension = GL.GetString(StringNameIndexed.Extensions, i);
      extensions.Add(extension);
    }

    OpenGlFeatureService.MaxUniformBlockSize =
        GL.GetInteger(GetPName.MaxUniformBlockSize);

    OpenGlFeatureService.SupportsBindlessTextures
        = extensions.Contains("GL_ARB_bindless_texture");

    OpenGlFeatureService.SupportsNamedBufferStorage
        = (!OpenGlVersionService.Es &&
           (OpenGlVersionService.MajorVersion > 4 ||
            (OpenGlVersionService.MajorVersion == 4 &&
             OpenGlVersionService.MinorVersion >= 5))) ||
          extensions.Contains("GL_ARB_direct_state_access");

    OpenGlFeatureService.SupportsSsbos
        = (!OpenGlVersionService.Es &&
           (OpenGlVersionService.MajorVersion > 4 ||
            (OpenGlVersionService.MajorVersion == 4 &&
             OpenGlVersionService.MinorVersion >= 3))) ||
          extensions.Contains("GL_ARB_shader_storage_buffer_object");

    OpenGlFeatureService.SupportsClipControl
        = (!OpenGlVersionService.Es &&
           (OpenGlVersionService.MajorVersion > 4 ||
            (OpenGlVersionService.MajorVersion == 4 &&
             OpenGlVersionService.MinorVersion >= 5))) ||
          extensions.Contains("GL_ARB_clip_control") ||
          extensions.Contains("GL_EXT_clip_control");

    OpenGlFeatureService.SupportsS3tc
        = !OpenGlVersionService.Es &&
          extensions.Contains("GL_EXT_texture_compression_s3tc");

    var vendor = GL.GetString(StringName.Vendor) ?? string.Empty;
    var renderer = GL.GetString(StringName.Renderer) ?? string.Empty;
    var version = GL.GetString(StringName.Version) ?? string.Empty;
    var driverSignature =
        $"{vendor}|{renderer}|{version}|{(OpenGlVersionService.Es ? "es" : "gl")}";

    OpenGlFeatureService.Vendor = vendor;
    OpenGlFeatureService.Renderer = renderer;
    OpenGlFeatureService.VersionString = version;
    OpenGlFeatureService.DriverSignature = driverSignature;
    OpenGlFeatureService.DriverKey = Convert.ToHexStringLower(
        XxHash64.Hash(Encoding.UTF8.GetBytes(driverSignature)));

    var numBinaryFormats = GL.GetInteger(GetPName.NumProgramBinaryFormats);
    var supportedFormats = new HashSet<int>();
    if (numBinaryFormats > 0) {
      var formats = new int[numBinaryFormats];
      GL.GetInteger(GetPName.ProgramBinaryFormats, formats);
      foreach (var format in formats) {
        supportedFormats.Add(format);
      }
    }

    OpenGlFeatureService.SupportedProgramBinaryFormats = supportedFormats;
    OpenGlFeatureService.SupportsProgramBinary =
        numBinaryFormats > 0 &&
        ((!OpenGlVersionService.Es &&
          (OpenGlVersionService.MajorVersion > 4 ||
           (OpenGlVersionService.MajorVersion == 4 &&
            OpenGlVersionService.MinorVersion >= 1) ||
           extensions.Contains("GL_ARB_get_program_binary"))) ||
         (OpenGlVersionService.Es &&
          (OpenGlVersionService.MajorVersion >= 3 ||
           extensions.Contains("GL_OES_get_program_binary"))));
  }
}