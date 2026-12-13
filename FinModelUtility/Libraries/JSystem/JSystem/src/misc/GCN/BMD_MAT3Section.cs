using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

using gx;

using jsystem.schema.j3dgraph.bmd;
using jsystem.schema.j3dgraph.bmd.mat3;

using schema.binary;
using schema.binary.attributes;

#pragma warning disable CS8604


namespace jsystem.GCN;

public partial class BMD {
  [BinarySchema]
  [BasePositionScope]
  [ProvideToContext]
  [Endianness(Endianness.BigEndian)]
  public partial class MAT3Section : IBinaryConvertible {
    public const string Signature = "MAT3";

    [CharCount(4)]
    private string magic_ = Signature;

    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    private uint size_;

    [RScopedSize(nameof(size_), IncludedHeaderBytes = 8)]
    private Mat3Data Data { get; } = new();

    [Ignore]
    private BmdPopulatedMaterial[]? populatedMaterials_;

    [Ignore]
    public BmdPopulatedMaterial[] PopulatedMaterials
      => this.populatedMaterials_ ??=
          this.MaterialEntries
              .Select((entry, index)
                          => new BmdPopulatedMaterial(this, index, entry))
              .ToArray();

    [Ignore]
    public ushort NrMaterials => this.Data.NrMaterials;

    [Ignore]
    public MaterialEntry[] MaterialEntries => this.Data.MaterialEntries;

    [Ignore]
    public ushort[] MaterialEntryIndieces => this.Data.MaterialEntryIndieces;

    [Ignore]
    public short[] TextureIndices => this.Data.TextureIndices;

    [Ignore]
    public GxCullMode[] CullModes => this.Data.CullModes;

    [Ignore]
    public Color[] MaterialColor => this.Data.MaterialColor;

    [Ignore]
    public Color[] LightColors => this.Data.LightColors;

    [Ignore]
    public Color[] AmbientColors => this.Data.AmbientColors;

    [Ignore]
    public Color[] TevColors => this.Data.TevColors;

    [Ignore]
    public Color[] TevKonstColors => this.Data.TevKonstColors;

    [Ignore]
    public AlphaCompare[] AlphaCompares => this.Data.AlphaCompares;

    [Ignore]
    public BlendFunction[] BlendFunctions => this.Data.BlendFunctions;

    [Ignore]
    public DepthFunction[] DepthFunctions => this.Data.DepthFunctions;

    [Ignore]
    public TevStageProps[] TevStages => this.Data.TevStages;

    [Ignore]
    public TevSwapMode[] TevSwapModes => this.Data.TevSwapModes;

    [Ignore]
    public TevSwapModeTable[] TevSwapModeTables => this.Data.TevSwapModeTables;

    [Ignore]
    public TexCoordGen[] TexCoordGens => this.Data.TexCoordGens;

    [Ignore]
    public ColorChannelControl[] ColorChannelControls
      => this.Data.ColorChannelControls;

    [Ignore]
    public TextureMatrixInfo[] TextureMatrices => this.Data.TextureMatrices;

    [Ignore]
    public TevOrder[] TevOrders => this.Data.TevOrders;

    [Ignore]
    public StringTable MaterialNameTable => this.Data.MaterialNameTable;

    [Ignore]
    public IReadOnlyList<IndirectTexture> IndirectTextures
      => this.Data.IndirectTextures;

    [BinarySchema]
    public partial struct BmdColor8 : IBinaryConvertible {
      public byte R;
      public byte G;
      public byte B;
      public byte A;

      public Color ToColor() => Color.FromArgb(this.A, this.R, this.G, this.B);
    }

    [BinarySchema]
    public partial struct BmdColor16 : IBinaryConvertible {
      public short R;
      public short G;
      public short B;
      public short A;

      public Color ToColor()
        => Color.FromArgb(
            Math.Abs(this.A) & byte.MaxValue,
            Math.Abs(this.R) & byte.MaxValue,
            Math.Abs(this.G) & byte.MaxValue,
            Math.Abs(this.B) & byte.MaxValue);
    }

    [BinarySchema]
    private sealed partial class Mat3Data : IBinaryConvertible {
      [InjectFromContext]
      private MAT3Section parent_ { get; set; }

      [WElementCountOf(nameof(materialEntryIndieces_))]
      public ushort NrMaterials { get; private set; }

      private readonly ushort padding_ = 0xffff;

      [WPointerToOrNull(nameof(materialEntries_))]
      private uint materialEntriesOffset_;

      [WPointerToOrNull(nameof(materialEntryIndieces_))]
      private uint materialEntryIndiecesOffset_;

      [WPointerToOrNull(nameof(materialNameTable_))]
      private uint materialNameTableOffset_;

      [WPointerToOrNull(nameof(indirectTextures_))]
      private uint indirectTexturesOffset_;

      [WPointerToOrNull(nameof(cullModes_))]
      private uint cullModesOffset_;

      [WPointerToOrNull(nameof(materialColor_))]
      private uint materialColorOffset_;

      [WPointerToOrNull(nameof(colorChannelCounts_))]
      private uint colorChannelCountsOffset_;

      [WPointerToOrNull(nameof(colorChannelControls_))]
      private uint colorChannelControlsOffset_;

      [WPointerToOrNull(nameof(ambientColors_))]
      private uint ambientColorsOffset_;

      [WPointerToOrNull(nameof(lightColors_))]
      private uint lightColorsOffset_;

      [WPointerToOrNull(nameof(texGenCounts_))]
      private uint texGenCountsOffset_;

      [WPointerToOrNull(nameof(texCoordGens_))]
      private uint texCoordGensOffset_;

      [WPointerToOrNull(nameof(postTexCoordGens_))]
      private uint postTexCoordGensOffset_;

      [WPointerToOrNull(nameof(textureMatrices_))]
      private uint textureMatricesOffset_;

      [WPointerToOrNull(nameof(postTexMatrices_))]
      private uint postTexMatricesOffset_;

      [WPointerToOrNull(nameof(textureIndices_))]
      private uint textureIndicesOffset_;

      [WPointerToOrNull(nameof(tevOrders_))]
      private uint tevOrdersOffset_;

      [WPointerToOrNull(nameof(tevColors_))]
      private uint tevColorsOffset_;

      [WPointerToOrNull(nameof(tevKonstColors_))]
      private uint tevKonstColorsOffset_;

      [WPointerToOrNull(nameof(tevCounts_))]
      private uint tevCountsOffset_;

      [WPointerToOrNull(nameof(tevStages_))]
      private uint tevStagesOffset_;

      [WPointerToOrNull(nameof(tevSwapModes_))]
      private uint tevSwapModesOffset_;

      [WPointerToOrNull(nameof(tevSwapModeTables_))]
      private uint tevSwapModeTablesOffset_;

      [WPointerToOrNull(nameof(fogModes_))]
      private uint fogModesOffset_;

      [WPointerToOrNull(nameof(alphaCompares_))]
      private uint alphaComparesOffset_;

      [WPointerToOrNull(nameof(blendFunctions_))]
      private uint blendFunctionsOffset_;

      [WPointerToOrNull(nameof(depthFunctions_))]
      private uint depthFunctionsOffset_;

      [WPointerToOrNull(nameof(zCompLocs_))]
      private uint zCompLocsOffset_;

      [WPointerToOrNull(nameof(dithers_))]
      private uint dithersOffset_;

      [WPointerToOrNull(nameof(nbtScales_))]
      private uint nbtScalesOffset_;

      [Ignore]
      private int[] SectionLengths_ => this.GetSectionLengths_();

      [Ignore]
      private int MaterialEntriesCount_ => this.SectionLengths_[0] / 332;

      [RAtPointerOrNull(nameof(materialEntriesOffset_))]
      [RElementCount(nameof(MaterialEntriesCount_))]
      private MaterialEntry[]? materialEntries_;

      [Ignore]
      public MaterialEntry[] MaterialEntries => this.materialEntries_ ?? [];

      [RAtPointerOrNull(nameof(materialEntryIndiecesOffset_))]
      [RElementCount(nameof(NrMaterials))]
      private ushort[]? materialEntryIndieces_;

      [Ignore]
      public ushort[] MaterialEntryIndieces
        => this.materialEntryIndieces_ ?? [];

      [RAtPointerOrNull(nameof(materialNameTableOffset_))]
      private StringTable? materialNameTable_;

      [Ignore]
      public StringTable MaterialNameTable => this.materialNameTable_!;

      [Ignore]
      private int IndirectTexturesCount_ => this.SectionLengths_[3] / 312;

      [RAtPointerOrNull(nameof(indirectTexturesOffset_))]
      [RElementCount(nameof(IndirectTexturesCount_))]
      private IndirectTexture[]? indirectTextures_;

      [Ignore]
      public IReadOnlyList<IndirectTexture> IndirectTextures
        => this.indirectTextures_ ?? [];

      [Ignore]
      private int CullModesCount_ => this.SectionLengths_[4] / 4;

      [RAtPointerOrNull(nameof(cullModesOffset_))]
      [RElementCount(nameof(CullModesCount_))]
      private GxCullMode[]? cullModes_;

      [Ignore]
      public GxCullMode[] CullModes => this.cullModes_ ?? [];

      [Ignore]
      private int MaterialColorCount_ => this.SectionLengths_[5] / 4;

      [RAtPointerOrNull(nameof(materialColorOffset_))]
      [RElementCount(nameof(MaterialColorCount_))]
      private BmdColor8[]? materialColor_;

      [Ignore]
      private Color[]? materialColorCache_;

      [Ignore]
      public Color[] MaterialColor
        => this.materialColorCache_ ??=
            this.materialColor_?.Select(c => c.ToColor()).ToArray() ?? [];

      [Ignore]
      private int ColorChannelCountsLength_ => this.SectionLengths_[6];

      [RAtPointerOrNull(nameof(colorChannelCountsOffset_))]
      [RElementCount(nameof(ColorChannelCountsLength_))]
      private byte[]? colorChannelCounts_;

      [Ignore]
      private int ColorChannelControlsCount_ => this.SectionLengths_[7] / 8;

      [RAtPointerOrNull(nameof(colorChannelControlsOffset_))]
      [RElementCount(nameof(ColorChannelControlsCount_))]
      private ColorChannelControl[]? colorChannelControls_;

      [Ignore]
      public ColorChannelControl[] ColorChannelControls
        => this.colorChannelControls_ ?? [];

      [Ignore]
      private int AmbientColorsCount_ => this.SectionLengths_[8] / 4;

      [RAtPointerOrNull(nameof(ambientColorsOffset_))]
      [RElementCount(nameof(AmbientColorsCount_))]
      private BmdColor8[]? ambientColors_;

      [Ignore]
      private Color[]? ambientColorsCache_;

      [Ignore]
      public Color[] AmbientColors
        => this.ambientColorsCache_ ??=
            this.ambientColors_?.Select(c => c.ToColor()).ToArray() ?? [];

      [Ignore]
      private int LightColorsCount_ => this.SectionLengths_[9] / 8;

      [RAtPointerOrNull(nameof(lightColorsOffset_))]
      [RElementCount(nameof(LightColorsCount_))]
      private BmdColor16[]? lightColors_;

      [Ignore]
      private Color[]? lightColorsCache_;

      [Ignore]
      public Color[] LightColors
        => this.lightColorsCache_ ??=
            this.lightColors_?.Select(c => c.ToColor()).ToArray() ?? [];

      [Ignore]
      private int TexGenCountsLength_ => this.SectionLengths_[10];

      [RAtPointerOrNull(nameof(texGenCountsOffset_))]
      [RElementCount(nameof(TexGenCountsLength_))]
      private byte[]? texGenCounts_;

      [Ignore]
      private int TexCoordGensCount_ => this.SectionLengths_[11] / 4;

      [RAtPointerOrNull(nameof(texCoordGensOffset_))]
      [RElementCount(nameof(TexCoordGensCount_))]
      private TexCoordGen[]? texCoordGens_;

      [Ignore]
      public TexCoordGen[] TexCoordGens => this.texCoordGens_ ?? [];

      [Ignore]
      private int PostTexCoordGensLength_ => this.SectionLengths_[12];

      [RAtPointerOrNull(nameof(postTexCoordGensOffset_))]
      [RElementCount(nameof(PostTexCoordGensLength_))]
      private byte[]? postTexCoordGens_;

      [Ignore]
      private int TextureMatricesCount_ => this.SectionLengths_[13] / 100;

      [RAtPointerOrNull(nameof(textureMatricesOffset_))]
      [RElementCount(nameof(TextureMatricesCount_))]
      private TextureMatrixInfo[]? textureMatrices_;

      [Ignore]
      public TextureMatrixInfo[] TextureMatrices
        => this.textureMatrices_ ?? [];

      [Ignore]
      private int PostTexMatricesLength_ => this.SectionLengths_[14];

      [RAtPointerOrNull(nameof(postTexMatricesOffset_))]
      [RElementCount(nameof(PostTexMatricesLength_))]
      private byte[]? postTexMatrices_;

      [Ignore]
      private int TextureIndicesCount_ => this.SectionLengths_[15] / 2;

      [RAtPointerOrNull(nameof(textureIndicesOffset_))]
      [RElementCount(nameof(TextureIndicesCount_))]
      private short[]? textureIndices_;

      [Ignore]
      public short[] TextureIndices => this.textureIndices_ ?? [];

      [Ignore]
      private int TevOrdersCount_ => this.SectionLengths_[16] / 4;

      [RAtPointerOrNull(nameof(tevOrdersOffset_))]
      [RElementCount(nameof(TevOrdersCount_))]
      private TevOrder[]? tevOrders_;

      [Ignore]
      public TevOrder[] TevOrders => this.tevOrders_ ?? [];

      [Ignore]
      private int TevColorsCount_ => this.SectionLengths_[17] / 8;

      [RAtPointerOrNull(nameof(tevColorsOffset_))]
      [RElementCount(nameof(TevColorsCount_))]
      private BmdColor16[]? tevColors_;

      [Ignore]
      private Color[]? tevColorsCache_;

      [Ignore]
      public Color[] TevColors
        => this.tevColorsCache_ ??=
            this.tevColors_?.Select(c => c.ToColor()).ToArray() ?? [];

      [Ignore]
      private int TevKonstColorsCount_ => this.SectionLengths_[18] / 4;

      [RAtPointerOrNull(nameof(tevKonstColorsOffset_))]
      [RElementCount(nameof(TevKonstColorsCount_))]
      private BmdColor8[]? tevKonstColors_;

      [Ignore]
      private Color[]? tevKonstColorsCache_;

      [Ignore]
      public Color[] TevKonstColors
        => this.tevKonstColorsCache_ ??=
            this.tevKonstColors_?.Select(c => c.ToColor()).ToArray() ?? [];

      [Ignore]
      private int TevCountsLength_ => this.SectionLengths_[19];

      [RAtPointerOrNull(nameof(tevCountsOffset_))]
      [RElementCount(nameof(TevCountsLength_))]
      private byte[]? tevCounts_;

      [Ignore]
      private int TevStagesCount_ => this.SectionLengths_[20] / 20;

      [RAtPointerOrNull(nameof(tevStagesOffset_))]
      [RElementCount(nameof(TevStagesCount_))]
      private TevStageProps[]? tevStages_;

      [Ignore]
      public TevStageProps[] TevStages => this.tevStages_ ?? [];

      [Ignore]
      private int TevSwapModesCount_ => this.SectionLengths_[21] / 4;

      [RAtPointerOrNull(nameof(tevSwapModesOffset_))]
      [RElementCount(nameof(TevSwapModesCount_))]
      private TevSwapMode[]? tevSwapModes_;

      [Ignore]
      public TevSwapMode[] TevSwapModes => this.tevSwapModes_ ?? [];

      [Ignore]
      private int TevSwapModeTablesCount_ => this.SectionLengths_[22] / 4;

      [RAtPointerOrNull(nameof(tevSwapModeTablesOffset_))]
      [RElementCount(nameof(TevSwapModeTablesCount_))]
      private TevSwapModeTable[]? tevSwapModeTables_;

      [Ignore]
      public TevSwapModeTable[] TevSwapModeTables
        => this.tevSwapModeTables_ ?? [];

      [Ignore]
      private int FogModesLength_ => this.SectionLengths_[23];

      [RAtPointerOrNull(nameof(fogModesOffset_))]
      [RElementCount(nameof(FogModesLength_))]
      private byte[]? fogModes_;

      [Ignore]
      private int AlphaComparesCount_ => this.SectionLengths_[24] / 8;

      [RAtPointerOrNull(nameof(alphaComparesOffset_))]
      [RElementCount(nameof(AlphaComparesCount_))]
      private AlphaCompare[]? alphaCompares_;

      [Ignore]
      public AlphaCompare[] AlphaCompares => this.alphaCompares_ ?? [];

      [Ignore]
      private int BlendFunctionsCount_ => this.SectionLengths_[25] / 4;

      [RAtPointerOrNull(nameof(blendFunctionsOffset_))]
      [RElementCount(nameof(BlendFunctionsCount_))]
      private BlendFunction[]? blendFunctions_;

      [Ignore]
      public BlendFunction[] BlendFunctions => this.blendFunctions_ ?? [];

      [Ignore]
      private int DepthFunctionsCount_ => this.SectionLengths_[26] / 4;

      [RAtPointerOrNull(nameof(depthFunctionsOffset_))]
      [RElementCount(nameof(DepthFunctionsCount_))]
      private DepthFunction[]? depthFunctions_;

      [Ignore]
      public DepthFunction[] DepthFunctions => this.depthFunctions_ ?? [];

      [Ignore]
      private int ZCompLocsLength_ => this.SectionLengths_[27];

      [RAtPointerOrNull(nameof(zCompLocsOffset_))]
      [RElementCount(nameof(ZCompLocsLength_))]
      private byte[]? zCompLocs_;

      [Ignore]
      private int DithersLength_ => this.SectionLengths_[28];

      [RAtPointerOrNull(nameof(dithersOffset_))]
      [RElementCount(nameof(DithersLength_))]
      private byte[]? dithers_;

      [Ignore]
      private int NbtScalesLength_ => this.SectionLengths_[29];

      [RAtPointerOrNull(nameof(nbtScalesOffset_))]
      [RElementCount(nameof(NbtScalesLength_))]
      private byte[]? nbtScales_;

      private int[] GetSectionLengths_() {
        uint[] offsets = [
            this.materialEntriesOffset_,
            this.materialEntryIndiecesOffset_,
            this.materialNameTableOffset_,
            this.indirectTexturesOffset_,
            this.cullModesOffset_,
            this.materialColorOffset_,
            this.colorChannelCountsOffset_,
            this.colorChannelControlsOffset_,
            this.ambientColorsOffset_,
            this.lightColorsOffset_,
            this.texGenCountsOffset_,
            this.texCoordGensOffset_,
            this.postTexCoordGensOffset_,
            this.textureMatricesOffset_,
            this.postTexMatricesOffset_,
            this.textureIndicesOffset_,
            this.tevOrdersOffset_,
            this.tevColorsOffset_,
            this.tevKonstColorsOffset_,
            this.tevCountsOffset_,
            this.tevStagesOffset_,
            this.tevSwapModesOffset_,
            this.tevSwapModeTablesOffset_,
            this.fogModesOffset_,
            this.alphaComparesOffset_,
            this.blendFunctionsOffset_,
            this.depthFunctionsOffset_,
            this.zCompLocsOffset_,
            this.dithersOffset_,
            this.nbtScalesOffset_,
        ];

        var sectionLengths = new int[30];
        for (var i = 0; i < 30; ++i) {
          if (offsets[i] == 0U) {
            continue;
          }

          var nextOffset = (int) this.parent_.size_;
          for (var j = i + 1; j < 30; ++j) {
            if (offsets[j] != 0U) {
              nextOffset = (int) offsets[j];
              break;
            }
          }

          sectionLengths[i] = nextOffset - (int) offsets[i];
        }

        return sectionLengths;
      }
    }
  }
}