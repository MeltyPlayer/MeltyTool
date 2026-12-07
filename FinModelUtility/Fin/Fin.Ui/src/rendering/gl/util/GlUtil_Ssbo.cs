using fin.ui.rendering.gl.buffers;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public readonly record struct GlBufferRangeBinding(
    int Id,
    int Offset,
    int Length);

public partial record GlState {
  public IGlBuffer?[] CurrentSsboBufferBaseIdByIndex { get; } = [
      null, null, null, null, null
  ];

  public GlBufferRangeBinding[] CurrentSsboBufferRangeByIndex { get; } =
      new GlBufferRangeBinding[5];
}

public static partial class GlUtil {
  public static void ResetSsboBufferBase() {
    for (var i = 0;
         i < currentState_.CurrentSsboBufferBaseIdByIndex.Length;
         ++i) {
      BindSsboBufferBase(i, null);
    }
  }

  public static void BindSsboBufferBase(int bindingIndex, IGlBuffer? buffer) {
    var binding = buffer == null
        ? default
        : new GlBufferRangeBinding(
            buffer.Id,
            buffer.GpuRangeOffset,
            buffer.GpuRangeLength);
    if (currentState_.CurrentSsboBufferRangeByIndex[bindingIndex] == binding) {
      return;
    }

    currentState_.CurrentSsboBufferBaseIdByIndex[bindingIndex] = buffer;
    currentState_.CurrentSsboBufferRangeByIndex[bindingIndex] = binding;
    if (buffer == null) {
      GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,
                        bindingIndex,
                        0);
    } else {
      GL.BindBufferRange(
          BufferRangeTarget.ShaderStorageBuffer,
          bindingIndex,
          buffer.Id,
          buffer.GpuRangeOffset,
          buffer.GpuRangeLength);
    }
  }
}