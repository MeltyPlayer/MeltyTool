using ttyd.schema.model.blocks;

namespace ttyd.api;

public interface IGroupTransformBakedFrames {
  void GetTransformsAtFrame(Group group,
                            int frame,
                            Span<float> buffer)
    => this.GetTransformsAtFrame(group, frame, 0, buffer);

  void GetTransformsAtFrame(Group group,
                            int frame,
                            int offsetInGroup,
                            Span<float> buffer);
}

public sealed class TtydBakedTransformKeyframes {
  private readonly int transformCount_;
  private readonly float[] sampleFrames_;
  private readonly float[] outTransformFrames_;
  private readonly float[]?[] inTransformFrames_;

  public TtydBakedTransformKeyframes(
      int transformCount,
      float[] sampleFrames,
      float[] outTransformFrames,
      float[]?[] inTransformFrames) {
    this.transformCount_ = transformCount;
    this.sampleFrames_ = sampleFrames;
    this.outTransformFrames_ = outTransformFrames;
    this.inTransformFrames_ = inTransformFrames;
    this.OutFrames = new BakedSampleView_(this, useInFrames: false);
    this.InFrames = new BakedSampleView_(this, useInFrames: true);
  }

  public int SampleCount => this.sampleFrames_.Length;
  public IGroupTransformBakedFrames OutFrames { get; }
  public IGroupTransformBakedFrames InFrames { get; }

  public float GetFrame(int sampleIndex) => this.sampleFrames_[sampleIndex];

  public bool HasDiscontinuity(int sampleIndex)
    => this.inTransformFrames_[sampleIndex] != null;

  public void GetTransformsOut(
      Group group,
      int sampleIndex,
      int offsetInGroup,
      Span<float> buffer) {
    var allTransformsAtSample = this.outTransformFrames_.AsSpan(
        this.transformCount_ * sampleIndex,
        this.transformCount_);
    allTransformsAtSample
        .Slice(group.TransformBaseIndex + offsetInGroup, buffer.Length)
        .CopyTo(buffer);
  }

  public void GetTransformsIn(
      Group group,
      int sampleIndex,
      int offsetInGroup,
      Span<float> buffer) {
    var inFrames = this.inTransformFrames_[sampleIndex];
    if (inFrames == null) {
      this.GetTransformsOut(group, sampleIndex, offsetInGroup, buffer);
      return;
    }

    inFrames
        .AsSpan(group.TransformBaseIndex + offsetInGroup, buffer.Length)
        .CopyTo(buffer);
  }

  private sealed class BakedSampleView_(
      TtydBakedTransformKeyframes owner,
      bool useInFrames) : IGroupTransformBakedFrames {
    public void GetTransformsAtFrame(
        Group group,
        int frame,
        int offsetInGroup,
        Span<float> buffer) {
      if (useInFrames) {
        owner.GetTransformsIn(group, frame, offsetInGroup, buffer);
      } else {
        owner.GetTransformsOut(group, frame, offsetInGroup, buffer);
      }
    }
  }
}

public sealed class TtydGroupTransformBakedFrames(
    int transformCount,
    float[] bakedTransformFrames)
    : IGroupTransformBakedFrames {
  public void GetTransformsAtFrame(
      Group group,
      int frame,
      int offsetInGroup,
      Span<float> buffer) {
      var allTransformsAtFrame
          = bakedTransformFrames.AsSpan(transformCount * frame,
                                              transformCount);
      allTransformsAtFrame
          .Slice(group.TransformBaseIndex + offsetInGroup, buffer.Length)
          .CopyTo(buffer);
    }
}