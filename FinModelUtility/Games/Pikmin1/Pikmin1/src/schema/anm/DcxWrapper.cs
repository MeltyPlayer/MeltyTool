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
    public AnimationFormat AnimationFormat { get; set; }

    [Ignore]
    private bool IsDca => this.AnimationFormat == AnimationFormat.DCA;

    [RIf(nameof(IsDca))]
    public Dca? Dca { get; set; }

    [Ignore]
    private bool IsDck => this.AnimationFormat == AnimationFormat.DCK;

    [RIf(nameof(IsDck))]
    public Dck? Dck { get; set; }

    [Ignore]
    public IDcx Dcx
      => this.IsDca ? this.Dca! :
          this.IsDck ? this.Dck! :
         throw new NotSupportedException();

    public override string ToString() => this.Dcx.ToString()!;
  }
}
