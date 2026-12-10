using System.Collections.Generic;

using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/HenriqueHartmann/speed-racer-great-plan-reimagined/blob/9dee5af5a6d0996e25fc240c31273dbd5873e3f3/tools/w3d/ifx.py
/// </summary>
[BinarySchema]
public sealed partial class W3d : IBinaryDeserializable {
  private readonly string magic_ = "IFX\0";

  public uint Version { get; set; }
  public uint Field3 { get; set; }
  public uint Size { get; set; }

  [Ignore]
  public IReadOnlyList<W3dBlock> Blocks { get; set; }

  [ReadLogic]
  private void ReadBlocks_(IBinaryReader br) {
    var blocks = new List<W3dBlock>();

    while (br.Position + 8 < br.Length) {
      blocks.Add(br.ReadNew<W3dBlock>());
      br.Align(4);
    }

    this.Blocks = blocks;
  }
}
