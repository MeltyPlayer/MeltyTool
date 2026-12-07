namespace fin.ui.rendering.gl;

public static class GlConstants {
  public const bool Compatibility = false;
  public const bool Debug
#if DEBUG
      = true;
#else
      = false;
#endif

  public const bool USE_REVERSED_DEPTH_BUFFER = true;
}