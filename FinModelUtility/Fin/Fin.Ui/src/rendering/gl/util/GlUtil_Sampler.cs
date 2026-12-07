using System.Runtime.CompilerServices;

using fin.model;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial record GlState {
  public int[] CurrentSamplerBindings { get; }
    = Enumerable.Repeat(0, MaterialConstants.MAX_TEXTURES + 1).ToArray();
}

public static partial class GlUtil {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void BindSampler(int samplerIndex, int value) {
    if (currentState_.CurrentSamplerBindings[samplerIndex] == value) {
      return;
    }

    GL.BindSampler(samplerIndex,
                   currentState_.CurrentSamplerBindings[samplerIndex] = value);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void UnbindSampler(int samplerIndex)
    => BindSampler(samplerIndex, 0);

  public static void OnSamplerDeleted(int samplerId) {
    if (currentState_ == null) {
      return;
    }

    for (var i = 0; i < currentState_.CurrentSamplerBindings.Length; ++i) {
      if (currentState_.CurrentSamplerBindings[i] == samplerId) {
        currentState_.CurrentSamplerBindings[i] = 0;
      }
    }
  }
}