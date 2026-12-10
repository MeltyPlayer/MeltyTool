using System;
using System.Linq;

using fin.image;
using fin.schema.data;
using fin.util.strings;

using grezzo.schema.cmb.luts;
using grezzo.schema.cmb.mats;
using grezzo.schema.cmb.qtrs;
using grezzo.schema.cmb.skl;
using grezzo.schema.cmb.sklm;
using grezzo.schema.cmb.tex;
using grezzo.schema.cmb.vatr;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb;

[BinarySchema]
[PositionScope]
public sealed partial class Cmb : IBinaryDeserializable {
  public readonly CmbHeader header = new();

  private const int TWEAK_AUTO_SIZE = -8;

  [Ignore]
  private bool SupportsQtrs_ => this.header.version.SupportsQtrs();

  [ReadLogic]
  private void InitSections_(IBinaryReader _) {
    this.skl = new("skl" + AsciiUtil.GetChar(0x20),
                   new Skl { Version = this.header.version });
    this.mats = new("mats", new Mats { Version = this.header.version }) {
        TweakReadSize = TWEAK_AUTO_SIZE,
    };
    this.sklm = new("sklm", new Sklm { Version = this.header.version });
    this.vatr = new() { Version = this.header.version };
  }

  [RAtPosition(nameof(header.sklOffset))]
  public PassThruReadOnlyStringMagicJankSizedSection<Skl> skl { get; set; }

  [Ignore]
  public readonly AutoStringMagicUInt32SizedSection<Qtrs> qtrs = new("qtrs");

  [ReadLogic]
  private void ReadQtrs_(IBinaryReader br) {
    if (this.SupportsQtrs_) {
      br.ScopedReadAt(this.header.qtrsOffset, () => this.qtrs.Read(br));
    }
  }

  /// <summary>
  ///   For some reason, the size for this section is wrong? We have to just ignore it.
  /// </summary>
  [RAtPosition(nameof(header.matsOffset))]
  public PassThruReadOnlyStringMagicJankSizedSection<Mats> mats { get; set; }

  [RAtPosition(nameof(header.texOffset))]
  public readonly AutoStringMagicUInt32SizedSection<Tex> tex
      = new("tex" + AsciiUtil.GetChar(0x20));

  [Ignore]
  public IImage[]? TextureImages { get; set; }

  [RAtPosition(nameof(header.sklmOffset))]
  public PassThruReadOnlyStringMagicJankSizedSection<Sklm> sklm { get; set; }

  [RAtPosition(nameof(header.lutsOffset))]
  public readonly AutoStringMagicUInt32SizedSection<Luts> luts
      = new("luts");

  [RAtPosition(nameof(header.vatrOffset))]
  public Vatr vatr { get; set; }

  [ReadLogic]
  private void ReadTexturesAndFaceIndices_(IBinaryReader br) {
    // TODO: Read this more accurately
    this.TextureImages
        = this.header.textureDataOffset == 0
            ? null
            : this.tex.Data.textures
                  .Select(t => br.ScopedReadAt(
                              this.header.textureDataOffset + t.DataOffset,
                              () => t.GetImageReader().ReadImage(br)))
                  .ToArray();

    // Add face indices to primitive sets
    var sklm = this.sklm.Data;
    foreach (var shape in sklm.shapes.shapes) {
      foreach (var pset in shape.primitiveSets) {
        var primitive = pset.primitive;
        // # Always * 2 even if ubyte is used...
        br.Position = this.header.faceIndicesOffset +
                      2 * primitive.offset;

        primitive.indices = new uint[primitive.indicesCount];
        for (var i = 0; i < primitive.indicesCount; ++i) {
          switch (primitive.dataType) {
            case DataType.UByte: {
              primitive.indices[i] = br.ReadByte();
              break;
            }
            case DataType.UShort: {
              primitive.indices[i] = br.ReadUInt16();
              break;
            }
            default: {
              throw new NotImplementedException();
            }
          }
        }
      }
    }
  }
}


/*pset.primitive.indices =
[int(readDataType(f, pset.primitive.dataType)) for _ in
range(pset.primitive.indicesCount)]*/