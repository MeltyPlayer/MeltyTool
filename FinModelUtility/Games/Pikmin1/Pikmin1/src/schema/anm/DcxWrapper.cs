using System;

using schema.binary;
using schema.binary.attributes;

namespace pikmin1.schema.anm {
  public enum AnimationFormat : uint {
    DCA = 2,
    DCK = 3,
  }

  [BinarySchema]
  public sealed partial class DcxWrapper : IBinaryConvertible {
    public AnimationFormat AnimationFormat { get; private set; }

    [RIf(nameof(AnimationFormat), IfCompare.Equal, AnimationFormat.DCA)]
    public Dca? Dca { get; set; }

    [RIf(nameof(AnimationFormat), IfCompare.Equal, AnimationFormat.DCK)]
    public Dck? Dck { get; set; }

    [Ignore]
    public IDcx Dcx
      => (IDcx?) this.Dca ??
         this.Dck ??
         throw new NotSupportedException();

    public override string ToString() => this.Dcx.ToString()!;
  }
}
