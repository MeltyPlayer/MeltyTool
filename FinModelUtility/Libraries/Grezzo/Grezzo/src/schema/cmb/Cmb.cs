using System;
using System.IO;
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
[ProvideToContext]
public sealed partial class Cmb : IBinaryConvertible {
  [Ignore]
  internal WriterLabel QtrsLabel { get; private set; }

  [Ignore]
  internal WriterLabel FaceIndicesLabel { get; private set; }

  [Ignore]
  internal WriterLabel TextureDataLabel { get; private set; }

  [Ignore]
  internal bool HasTextureData
    => this.header.textureDataOffset != 0 &&
       this.tex.Data.textures.Any(t => t.RawData != null);

  [WLogic]
  private void InitWriteLabels_(IBinaryWriter bw) {
    this.QtrsLabel = bw.CreateLabel();
    this.FaceIndicesLabel = bw.CreateLabel();
    this.TextureDataLabel = bw.CreateLabel();

    if (this.HasTextureData) {
      var nextOffset = 0u;
      foreach (var t in this.tex.Data.textures) {
        if (t.RawData != null) {
          t.DataOffset = nextOffset;
          nextOffset += (uint) t.RawData.Length;
          nextOffset = (nextOffset + 3u) & ~3u;
        }
      }
    }
  }

  [ProvideToContext]
  public readonly CmbHeader header = new();

  private const int TWEAK_AUTO_SIZE = -8;

  [Ignore]
  [ProvideToContext]
  private Version Version_ => this.header.version;

  [Ignore]
  private bool SupportsQtrs_ => this.header.version.SupportsQtrs();

  [RAtPointer(nameof(header.sklOffset))]
  public readonly PassThruStringMagicJankSizedSection<Skl> skl
      = new("skl" + AsciiUtil.GetChar(0x20), new Skl());

  [Ignore]
  public readonly AutoStringMagicUInt32SizedSection<Qtrs> qtrs = new("qtrs");

  [RLogic]
  private void ReadQtrs_(IBinaryReader br) {
    if (this.SupportsQtrs_) {
      br.ScopedReadAt(this.header.qtrsOffset, () => this.qtrs.Read(br));
    }
  }

  [WLogic]
  private void WriteQtrs_(IBinaryWriter bw) {
    if (this.SupportsQtrs_) {
      bw.Align(4);
      bw.MarkLabel(this.QtrsLabel);
      this.qtrs.Write(bw);
    }
  }

  /// <summary>
  ///   For some reason, the size for this section is wrong? We have to just ignore it.
  /// </summary>
  [RAtPointer(nameof(header.matsOffset))]
  public readonly PassThruStringMagicJankSizedSection<Mats> mats
      = new("mats", new Mats()) { TweakReadSize = TWEAK_AUTO_SIZE };

  [RAtPointer(nameof(header.texOffset))]
  public readonly AutoStringMagicUInt32SizedSection<Tex> tex
      = new("tex" + AsciiUtil.GetChar(0x20));

  [Ignore]
  public IImage[]? TextureImages { get; set; }

  [RAtPointer(nameof(header.sklmOffset))]
  public readonly PassThruStringMagicJankSizedSection<Sklm> sklm
      = new("sklm", new Sklm());

  [RAtPointer(nameof(header.lutsOffset))]
  public readonly AutoStringMagicUInt32SizedSection<Luts> luts
      = new("luts");

  [RAtPointer(nameof(header.vatrOffset))]
  public readonly Vatr vatr = new();

  [RLogic]
  private void ReadTextures_(IBinaryReader br) {
    if (this.header.textureDataOffset == 0) {
      this.TextureImages = null;
      return;
    }

    var textures = this.tex.Data.textures;
    this.TextureImages = new IImage[textures.Length];
    for (var i = 0; i < textures.Length; ++i) {
      var t = textures[i];
      var rawBytes = br.ScopedReadAt(
          this.header.textureDataOffset + t.DataOffset,
          () => br.ReadBytes((int) t.dataLength));
      t.RawData = rawBytes;
      using var texBr = new SchemaBinaryReader(
          new MemoryStream(rawBytes),
          br.Endianness);
      this.TextureImages[i] = t.GetImageReader().ReadImage(texBr);
    }
  }

  [WLogic]
  private void MarkFaceIndicesStart_(IBinaryWriter bw) {
    bw.Align(4);
    bw.MarkLabel(this.FaceIndicesLabel);
  }

  [WEmitDeferredAt("faceIndices")]
  [WLogic]
  private void WriteTextureData_(IBinaryWriter bw) {
    if (!this.HasTextureData) {
      return;
    }

    bw.Align(0x80);
    bw.MarkLabel(this.TextureDataLabel);
    var startPos = bw.GetLocalPosition();
    foreach (var t in this.tex.Data.textures) {
      if (t.RawData != null) {
        var targetPos = startPos + t.DataOffset;
        while (bw.GetLocalPosition() < targetPos) {
          bw.WriteByte(0);
        }

        bw.WriteBytes(t.RawData);
      }
    }
  }
}