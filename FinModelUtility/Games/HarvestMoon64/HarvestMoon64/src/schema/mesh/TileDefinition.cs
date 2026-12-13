using System.Drawing;

using schema.binary;
using schema.binary.attributes;

namespace hm64.schema.mesh;

[BinarySchema]
public partial class TileDefinition : IBinaryConvertible {
  private uint pointer_;

  public byte YOffset { get; set; }
  public byte FallbackH { get; set; }
  public byte RawTexIndex { get; set; }

  [ElementCount(IntegerType.Byte)]
  public Vertex[] Vertices { get; set; }

  [UntilPredicate(nameof(IsLastCommand_), IncludeTerminator = true)]
  public TileCommand[] Commands { get; set; } = [];

  private static bool IsLastCommand_(TileCommand command)
    => command.Flags.IsLastCommand;

  [Ignore]
  private Face[]? faces_;

  [Ignore]
  public IReadOnlyList<Face> Faces => this.faces_ ??= this.BuildFaces_();

  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/harvestwhisperer/hm64-decomp/blob/master/tools/modding/map/blender_import.py#L574
  /// </summary>
  private Face[] BuildFaces_() {
    var faces = new List<Face>();
    var currentSolidColor = Color.White;

    foreach (var cmd in this.Commands) {
      var isTextured = cmd.Flags.IsTextured;
      var isQuad = cmd.Flags.IsQuad;

      TileUv[]? tileUvs = null;
      if (isTextured) {
        if (cmd.BaseUvs != null) {
          tileUvs = isQuad && cmd.QuadUv != null
              ? [.. cmd.BaseUvs, cmd.QuadUv]
              : [.. cmd.BaseUvs];
        }
        currentSolidColor = Color.White;
      } else if (cmd.SolidColor is { } color) {
        currentSolidColor = Color.FromArgb(color.R, color.G, color.B);
      }

      faces.Add(new Face {
          Color = currentSolidColor,
          Vertices = UnpackTriangleIndices_(
              cmd.Triangle1,
              cmd.Flags.Tri1Permutation),
          IsTextured = isTextured,
          TileUvs = tileUvs,
      });

      if (isQuad && cmd.Triangle2 is { } tri2) {
        faces.Add(new Face {
            Color = currentSolidColor,
            Vertices = UnpackTriangleIndices_(
                tri2,
                cmd.Flags.Tri2Permutation),
            IsTextured = isTextured,
            TileUvs = null,
        });
      }
    }

    return [.. faces];
  }

  private static (uint, uint, uint) UnpackTriangleIndices_(
      PackedTriangle packed,
      uint permutationFlag) {
    uint i1 = packed.I1;
    uint i2 = packed.I2;
    uint i3 = packed.I3;

    return permutationFlag switch {
        0 => (i1, i2, i3),
        1 => (i2, i3, i1),
        _ => (i3, i1, i2)
    };
  }
}

[BinarySchema]
public partial class TileCommand : IBinaryConvertible {
  public TileCommandFlags Flags { get; set; }

  [RIf(nameof(HasUnk_))]
  public ushort? Unk { get; set; }

  [RIf(nameof(IsTextured_))]
  [ElementCount(3)]
  public TileUv[]? BaseUvs { get; set; }

  [RIf(nameof(IsTexturedQuad_))]
  public TileUv? QuadUv { get; set; }

  [RIf(nameof(IsUntextured_))]
  public TileSolidColor? SolidColor { get; set; }

  public PackedTriangle Triangle1 { get; set; }

  [RIf(nameof(IsQuad_))]
  public PackedTriangle? Triangle2 { get; set; }

  [Ignore]
  private bool HasUnk_ => this.Flags.HasUnk;

  [Ignore]
  private bool IsTextured_ => this.Flags.IsTextured;

  [Ignore]
  private bool IsUntextured_ => !this.Flags.IsTextured;

  [Ignore]
  private bool IsQuad_ => this.Flags.IsQuad;

  [Ignore]
  private bool IsTexturedQuad_ => this.Flags.IsTextured && this.Flags.IsQuad;
}

[BitField(IntegerType.Byte)]
public partial struct TileCommandFlags : IBinaryConvertible {
  [Bits(2)]
  public partial byte Tri2Permutation { get; set; }

  [Bits(2)]
  public partial byte Tri1Permutation { get; set; }

  [Bits(1)]
  public partial bool IsLastCommand { get; set; }

  [Bits(1)]
  public partial bool HasUnk { get; set; }

  [Bits(1)]
  public partial bool IsQuad { get; set; }

  [Bits(1)]
  public partial bool IsTextured { get; set; }
}

[BitField(IntegerType.UInt16)]
[Endianness(Endianness.LittleEndian)]
public partial struct PackedTriangle : IBinaryConvertible {
  [Bits(5)]
  public partial byte I3 { get; set; }

  [Bits(5)]
  public partial byte I2 { get; set; }

  [Bits(5)]
  public partial byte I1 { get; set; }

  [Bits(1)]
  public partial bool Unused { get; set; }
}

[BinarySchema]
public partial struct TileSolidColor : IBinaryConvertible {
  public byte R { get; set; }
  public byte G { get; set; }
  public byte B { get; set; }
}

public class Face {
  public required (uint, uint, uint) Vertices { get; init; }
  public required Color Color { get; init; }
  public required bool IsTextured { get; init; }
  public TileUv[]? TileUvs { get; init; }
}

[BinarySchema]
public sealed partial class TileUv : IBinaryConvertible {
  public byte VertexIndex { get; set; }
  public byte S { get; set; }
  public byte T { get; set; }
}