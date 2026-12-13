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
[BasePositionScope]
public sealed partial class Cmb : IBinaryDeserializable {
  public readonly CmbHeader header = new();

  private const int TWEAK_AUTO_SIZE = -8;

  [Ignore]
  [ProvideToContext]
  private Version Version_ => this.header.version;

  [Ignore]
  private bool SupportsQtrs_ => this.header.version.SupportsQtrs();

  [RAtPointer(nameof(header.sklOffset))]
  public readonly PassThruReadOnlyStringMagicJankSizedSection<Skl> skl
      = new("skl" + AsciiUtil.GetChar(0x20), new Skl());

  [Ignore]
  public readonly AutoStringMagicUInt32SizedSection<Qtrs> qtrs = new("qtrs");

  [RLogic]
  private void ReadQtrs_(IBinaryReader br) {
    if (this.SupportsQtrs_) {
      br.ScopedReadAt(this.header.qtrsOffset, () => this.qtrs.Read(br));
    }
  }

  /// <summary>
  ///   For some reason, the size for this section is wrong? We have to just ignore it.
  /// </summary>
  [RAtPointer(nameof(header.matsOffset))]
  public readonly PassThruReadOnlyStringMagicJankSizedSection<Mats> mats
      = new("mats", new Mats()) { TweakReadSize = TWEAK_AUTO_SIZE };

  [RAtPointer(nameof(header.texOffset))]
  public readonly AutoStringMagicUInt32SizedSection<Tex> tex
      = new("tex" + AsciiUtil.GetChar(0x20));

  [Ignore]
  public IImage[]? TextureImages { get; set; }

  [RAtPointer(nameof(header.sklmOffset))]
  public readonly PassThruReadOnlyStringMagicJankSizedSection<Sklm> sklm
      = new("sklm", new Sklm());

  [RAtPointer(nameof(header.lutsOffset))]
  public readonly AutoStringMagicUInt32SizedSection<Luts> luts
      = new("luts");

  [RAtPointer(nameof(header.vatrOffset))]
  public readonly Vatr vatr = new();

  [RLogic]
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