using fin.ui.rendering.gl.buffers;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial record GlState {
  public int CurrentUboDataId { get; set; }
  public int[] CurrentUboBufferBaseIdByIndex { get; } = [0, 0, 0, 0, 0];
  public GlBufferRangeBinding[] CurrentUboBufferRangeByIndex { get; } = new GlBufferRangeBinding[5];
}

public static partial class GlUtil {
  public static void ResetUboData() => BindUboData(0);

  public static void BindUboData(int uboId) {
    if (currentState_.CurrentUboDataId == uboId) {
      return;
    }

    currentState_.CurrentUboDataId = uboId;
    GL.BindBuffer(BufferTarget.UniformBuffer, uboId);
  }

  public static void ResetUboBufferBase() {
    for (var i = 0;
         i < currentState_.CurrentUboBufferBaseIdByIndex.Length;
         ++i) {
      BindUboBufferBase(i, 0);
    }
  }

  public static void BindUboBufferBase(int bindingIndex, int uboId) {
    var binding = uboId == 0 ? default : new GlBufferRangeBinding(uboId, 0, -1);
    if (currentState_.CurrentUboBufferRangeByIndex[bindingIndex] == binding) {
      return;
    }

    currentState_.CurrentUboBufferBaseIdByIndex[bindingIndex] = uboId;
    currentState_.CurrentUboBufferRangeByIndex[bindingIndex] = binding;
    GL.BindBufferBase(BufferRangeTarget.UniformBuffer,
                      bindingIndex,
                      uboId);
  }

  public static void BindUboBufferBase(int bindingIndex, IGlBuffer? buffer) {
    if (buffer == null) {
      BindUboBufferBase(bindingIndex, 0);
      return;
    }

    var binding = new GlBufferRangeBinding(
        buffer.Id,
        buffer.GpuRangeOffset,
        buffer.GpuRangeLength);
    if (currentState_.CurrentUboBufferRangeByIndex[bindingIndex] == binding) {
      return;
    }

    currentState_.CurrentUboBufferBaseIdByIndex[bindingIndex] = buffer.Id;
    currentState_.CurrentUboBufferRangeByIndex[bindingIndex] = binding;
    GL.BindBufferRange(
        BufferRangeTarget.UniformBuffer,
        bindingIndex,
        buffer.Id,
        buffer.GpuRangeOffset,
        buffer.GpuRangeLength);
  }
}