using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

using gx;

using jsystem.G3D_Binary_File_Format;
using jsystem.schema.j3dgraph.bmd;
using jsystem.schema.j3dgraph.bmd.mat3;

using schema.binary;
using schema.binary.attributes;

#pragma warning disable CS8604


namespace jsystem.GCN;

public partial class BMD {
  [BinarySchema]
  [BasePositionScope]
  public partial class MAT3Section : IBinaryDeserializable {
    public const string Signature = "MAT3";
    private readonly string magic_ = Signature;
    private uint size_;

    public ushort NrMaterials;
    private readonly ushort padding_ = 0xffff;
    public readonly uint[] Offsets = new uint[30];

    [Ignore]
    public MaterialEntry[] MaterialEntries;
    [Ignore]
    public BmdPopulatedMaterial[] PopulatedMaterials { get; set; }
    [Ignore]
    public ushort[] MaterialEntryIndieces;
    [Ignore]
    public short[] TextureIndices;
    [Ignore]
    public GxCullMode[] CullModes;
    [Ignore]
    public Color[] MaterialColor;
    [Ignore]
    public Color[] LightColors;
    [Ignore]
    public Color[] AmbientColors;
    [Ignore]
    public Color[] TevColors;
    [Ignore]
    public Color[] TevKonstColors;
    [Ignore]
    public AlphaCompare[] AlphaCompares;
    [Ignore]
    public BlendFunction[] BlendFunctions;
    [Ignore]
    public DepthFunction[] DepthFunctions;
    [Ignore]
    public TevStageProps[] TevStages;
    [Ignore]
    public TevSwapMode[] TevSwapModes;
    [Ignore]
    public TevSwapModeTable[] TevSwapModeTables;
    [Ignore]
    public TexCoordGen[] TexCoordGens;
    [Ignore]
    public ColorChannelControl[] ColorChannelControls;
    [Ignore]
    public TextureMatrixInfo[] TextureMatrices;
    [Ignore]
    public TevOrder[] TevOrders;
    [Ignore]
    public StringTable MaterialNameTable;

    [Ignore]
    public readonly List<IndirectTexture> IndirectTextures = [];

    [RLogic]
    private void ReadTables_(IBinaryReader br) {
      int[] sectionLengths = this.GetSectionLengths();

      // TODO: There is a bunch more data that isn't even read yet:
      // https://github.com/RenolY2/SuperBMD/blob/ccc86e21493275bcd9d86f65b516b85d95c83abd/SuperBMDLib/source/Materials/Enums/Mat3OffsetIndex.cs

      br.Position = (long) this.Offsets[0];
      this.MaterialEntries = br.ReadNews<MaterialEntry>(sectionLengths[0] / 332);

      br.Position = (long) this.Offsets[1];
      this.MaterialEntryIndieces = br.ReadUInt16s((int) this.NrMaterials);

      br.Position = (long) this.Offsets[2];
      this.MaterialNameTable = br.ReadNew<StringTable>();

      var indirectTexturesOffset =
          br.Position = this.Offsets[3];
      this.IndirectTextures.Clear();
      while ((br.Position - indirectTexturesOffset) < sectionLengths[3]) {
        this.IndirectTextures.Add(
            br.ReadNew<IndirectTexture>());
      }

      br.Position = (long) this.Offsets[4];
      this.CullModes = new GxCullMode[sectionLengths[4] / 4];
      for (var index = 0; index < sectionLengths[4] / 4; ++index)
        this.CullModes[index] = (GxCullMode) br.ReadInt32();

      br.Position = (long) this.Offsets[5];
      this.MaterialColor = new Color[sectionLengths[5] / 4];
      for (int index = 0; index < sectionLengths[5] / 4; ++index)
        this.MaterialColor[index] = br.ReadColor8();

      br.Position = (long) this.Offsets[7];
      this.ColorChannelControls =
          br.ReadNews<ColorChannelControl>(sectionLengths[7] / 8);

      br.Position = (long) this.Offsets[8];
      this.AmbientColors = new Color[sectionLengths[8] / 4];
      for (int index = 0; index < sectionLengths[8] / 4; ++index)
        this.AmbientColors[index] = br.ReadColor8();

      br.Position = this.Offsets[9];
      this.LightColors = new Color[sectionLengths[9] / 8];
      for (int index = 0; index < this.LightColors.Length; ++index) {
        this.LightColors[index] = br.ReadColor16();
      }

      // TODO: Add support for texgen counts (10)

      br.Position = this.Offsets[11];
      this.TexCoordGens = br.ReadNews<TexCoordGen>(sectionLengths[11] / 4);

      // TODO: Add support for post tex coord gens (12)

      br.Position = (long) this.Offsets[13];
      this.TextureMatrices =
          br.ReadNews<TextureMatrixInfo>(sectionLengths[13] / 100);

      // TODO: Add support for post tex matrices (14)

      br.Position = (long) this.Offsets[15];
      this.TextureIndices = br.ReadInt16s(sectionLengths[15] / 2);

      br.Position = (long) this.Offsets[16];
      this.TevOrders = br.ReadNews<TevOrder>(sectionLengths[16] / 4);

      br.Position = (long) this.Offsets[17];
      this.TevColors = new Color[sectionLengths[17] / 8];
      for (int index = 0; index < this.TevColors.Length; ++index)
        this.TevColors[index] = br.ReadColor16();

      br.Position = (long) this.Offsets[18];
      this.TevKonstColors = new Color[sectionLengths[18] / 4];
      for (int index = 0; index < this.TevKonstColors.Length; ++index)
        this.TevKonstColors[index] = br.ReadColor8();

      // TODO: Add support for tev counts (19)

      br.Position = (long) this.Offsets[20];
      this.TevStages = br.ReadNews<TevStageProps>(sectionLengths[20] / 20);

      br.Position = (long) this.Offsets[21];
      this.TevSwapModes = br.ReadNews<TevSwapMode>(sectionLengths[21] / 4);

      br.Position = (long) this.Offsets[22];
      this.TevSwapModeTables =
          br.ReadNews<TevSwapModeTable>(sectionLengths[22] / 4);

      // TODO: Add support for fog modes (23)

      br.Position = (long) this.Offsets[24];
      this.AlphaCompares = br.ReadNews<AlphaCompare>(sectionLengths[24] / 8);

      br.Position = (long) this.Offsets[25];
      this.BlendFunctions =
          br.ReadNews<BlendFunction>(sectionLengths[25] / 4);

      br.Position = (long) this.Offsets[26];
      this.DepthFunctions =
          br.ReadNews<DepthFunction>(sectionLengths[26] / 4);

      br.Position = (long) this.size_;

      // TODO: Add support for nbt scale (29)

      this.PopulatedMaterials = this.MaterialEntries
                                    .Select(
                                        (entry, index)
                                            => new BmdPopulatedMaterial(
                                                this,
                                                index,
                                                entry))
                                    .ToArray();
    }

    public int[] GetSectionLengths() {
      int[] numArray = new int[30];
      for (int index1 = 0; index1 < 30; ++index1) {
        int num1 = 0;
        if (this.Offsets[index1] != 0U) {
          int num2 = (int) this.size_;
          for (int index2 = index1 + 1; index2 < 30; ++index2) {
            if (this.Offsets[index2] != 0U) {
              num2 = (int) this.Offsets[index2];
              break;
            }
          }

          num1 = num2 - (int) this.Offsets[index1];
        }

        numArray[index1] = num1;
      }

      return numArray;
    }
  }
}