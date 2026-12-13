using System;
using System.Linq;
using System.Numerics;

using fin.color;
using fin.util.asserts;

using gx;
using gx.displayList;

using jsystem.schema.j3dgraph.bmd.vtx1;

using schema.binary;
using schema.binary.attributes;

#pragma warning disable CS8604


namespace jsystem.GCN;

public partial class BMD {
  [BinarySchema]
  [BasePositionScope]
  [ProvideToContext]
  [Endianness(Endianness.BigEndian)]
  public partial class VTX1Section : IBinaryConvertible {
    public const string Signature = "VTX1";

    [CharCount(4)]
    private string magic_ = Signature;

    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    private uint size_;

    [RScopedSize(nameof(size_), IncludedHeaderBytes = 8)]
    private Vtx1Data Data { get; } = new();

    [Ignore]
    public ArrayFormat[] ArrayFormats => this.Data.ArrayFormats;

    [Ignore]
    public IColor[][] Colors => this.Data.Colors;

    [Ignore]
    public Vector2[][] TexCoords => this.Data.TexCoords;

    [Ignore]
    public Vector3[] Positions => this.Data.Positions;

    [Ignore]
    public Vector3[] Normals => this.Data.Normals;

    [Ignore]
    public Vector3[] Tangents => this.Data.Tangents;

    [Ignore]
    public Vector3[] Binormals => this.Data.Binormals;

    [BinarySchema]
    private sealed partial class Vtx1Data : IBinaryConvertible {
      [InjectFromContext]
      private VTX1Section parent_ { get; set; }

      [Ignore]
      public IColor[][] Colors = new IColor[2][];

      [Ignore]
      public Vector2[][] TexCoords = new Vector2[8][];

      [Ignore]
      public uint ArrayFormatOffset;

      [Ignore]
      public readonly uint[] Offsets = new uint[13];

      [Ignore]
      public ArrayFormat[] ArrayFormats = [];

      [Ignore]
      public Vector3[] Positions = [];

      [Ignore]
      public Vector3[] Normals = [];

      [Ignore]
      public Vector3[] Tangents = [];

      [Ignore]
      public Vector3[] Binormals = [];

      [RLogic]
      private void ReadBody_(IBinaryReader br) {
        this.ArrayFormatOffset = br.ReadUInt32();
        br.ReadUInt32s(this.Offsets);

        var arrayFormatCount = this.Offsets.Count(o => o != 0U);
        br.Position = (long) this.ArrayFormatOffset;
        this.ArrayFormats = br.ReadNews<ArrayFormat>(arrayFormatCount);

        int index1 = 0;
        for (int k = 0; k < 13; ++k) {
          if (this.Offsets[k] != 0U) {
            ArrayFormat arrayFormat = this.ArrayFormats[index1];
            int length2 = this.GetLength_(k);
            br.Position = (long) this.Offsets[k];
            if (arrayFormat.ArrayType is GxVertexAttribute.Color0
                                         or GxVertexAttribute.Color1) {
              this.ReadColorArray_(arrayFormat, length2, br);
            } else {
              this.ReadVertexArray_(arrayFormat, length2, br);
            }

            ++index1;
          }
        }
      }

      [WLogic]
      private void WriteBody_(IBinaryWriter bw) {
        var arrayFormatLabel = bw.CreateLabel();
        bw.WritePointerToLabel(IntegerType.UInt32, arrayFormatLabel);

        var offsetLabels = new WriterLabel?[13];
        for (var k = 0; k < 13; ++k) {
          if (this.Offsets[k] != 0U) {
            var label = bw.CreateLabel();
            offsetLabels[k] = label;
            bw.WritePointerToLabel(IntegerType.UInt32, label);
          } else {
            bw.WriteUInt32(0);
          }
        }

        bw.Align(4);
        bw.MarkLabel(arrayFormatLabel);
        foreach (var arrayFormat in this.ArrayFormats) {
          arrayFormat.Write(bw);
        }

        var index1 = 0;
        for (var k = 0; k < 13; ++k) {
          if (offsetLabels[k] is { } label) {
            bw.Align(4);
            bw.MarkLabel(label);

            var arrayFormat = this.ArrayFormats[index1++];
            if (arrayFormat.ArrayType is GxVertexAttribute.Color0
                                         or GxVertexAttribute.Color1) {
              this.WriteColorArray_(arrayFormat, bw);
            } else {
              this.WriteVertexArray_(arrayFormat, bw);
            }
          }
        }
      }

      private int GetLength_(int k) {
        int offset = (int) this.Offsets[k];
        for (int index = k + 1; index < 13; ++index) {
          if (this.Offsets[index] != 0U)
            return (int) this.Offsets[index] - offset;
        }

        return (int) this.parent_.size_ - offset;
      }

      private void ReadVertexArray_(
          ArrayFormat Format,
          int dataLength,
          IBinaryReader br) {
        var axisComponentType = (GxAxisComponentType) Format.DataType;
        var valueCount = dataLength / axisComponentType.GetByteCount();
        var componentCount = GxAttributeUtil.GetComponentCount(
            Format.ArrayType,
            Format.ComponentCountType);
        var vectorCount = valueCount / componentCount;

        switch (Format.ArrayType) {
          case GxVertexAttribute.Position: {
            this.Positions = new Vector3[vectorCount];
            for (var i = 0; i < vectorCount; ++i) {
              this.Positions[i] = GxAttributeUtil.ReadPosition(
                  br,
                  Format.ComponentCountType,
                  axisComponentType,
                  Format.DecimalPoint);
            }

            break;
          }
          case GxVertexAttribute.Normal: {
            this.Normals = new Vector3[vectorCount];
            for (var i = 0; i < vectorCount; ++i) {
              this.Normals[i] = GxAttributeUtil.ReadNormal(
                  br,
                  Format.ComponentCountType,
                  axisComponentType,
                  Format.DecimalPoint);
            }

            break;
          }
          case >= GxVertexAttribute.Tex0Coord
               and <= GxVertexAttribute.Tex7Coord: {
            var texCoordIndex = Format.ArrayType - GxVertexAttribute.Tex0Coord;
            var texCoords = this.TexCoords[texCoordIndex]
                = new Vector2[vectorCount];
            for (var i = 0; i < vectorCount; ++i) {
              texCoords[i] = GxAttributeUtil.ReadTexCoord(
                  br,
                  Format.ComponentCountType,
                  axisComponentType,
                  Format.DecimalPoint);
            }

            break;
          }
          default:
            throw new NotImplementedException();
        }
      }

      private void WriteVertexArray_(ArrayFormat Format, IBinaryWriter bw) {
        var axisComponentType = (GxAxisComponentType) Format.DataType;

        switch (Format.ArrayType) {
          case GxVertexAttribute.Position: {
            foreach (var position in this.Positions) {
              GxAttributeUtil.WritePosition(
                  bw,
                  position,
                  Format.ComponentCountType,
                  axisComponentType,
                  Format.DecimalPoint);
            }

            break;
          }
          case GxVertexAttribute.Normal: {
            foreach (var normal in this.Normals) {
              GxAttributeUtil.WriteNormal(
                  bw,
                  normal,
                  Format.ComponentCountType,
                  axisComponentType,
                  Format.DecimalPoint);
            }

            break;
          }
          case >= GxVertexAttribute.Tex0Coord
               and <= GxVertexAttribute.Tex7Coord: {
            var texCoordIndex = Format.ArrayType - GxVertexAttribute.Tex0Coord;
            foreach (var texCoord in this.TexCoords[texCoordIndex]) {
              GxAttributeUtil.WriteTexCoord(
                  bw,
                  texCoord,
                  Format.ComponentCountType,
                  axisComponentType,
                  Format.DecimalPoint);
            }

            break;
          }
          default:
            throw new NotImplementedException();
        }
      }

      /// <summary>
      ///   Colors are a special case:
      ///   https://wiki.cloudmodding.com/tww/BMD_and_BDL#Data_Types
      /// </summary>
      private void ReadColorArray_(
          ArrayFormat Format,
          int byteLength,
          IBinaryReader br) {
        var colorIndex = Format.ArrayType - GxVertexAttribute.Color0;

        var colorDataType = (GxColorComponentType) Format.DataType;
        var expectedComponentCount = colorDataType switch {
            GxColorComponentType.RGB565 => 3,
            GxColorComponentType.RGB8   => 3,
            GxColorComponentType.RGBX8  => 4,
            GxColorComponentType.RGBA4  => 4,
            GxColorComponentType.RGBA6  => 4,
            GxColorComponentType.RGBA8  => 4,
            _                           => throw new ArgumentOutOfRangeException()
        };

        var actualComponentCount
            = GxAttributeUtil.GetColorComponentCount(Format.ComponentCountType);
        Asserts.Equal(expectedComponentCount, actualComponentCount);

        var colorCount = colorDataType switch {
            GxColorComponentType.RGB565 => byteLength / 2,
            GxColorComponentType.RGB8   => byteLength / 3,
            GxColorComponentType.RGBX8  => byteLength / 4,
            GxColorComponentType.RGBA4  => byteLength / 2,
            GxColorComponentType.RGBA6  => byteLength / 3,
            GxColorComponentType.RGBA8  => byteLength / 4,
            _                           => throw new ArgumentOutOfRangeException()
        };

        var colors = this.Colors[colorIndex] = new IColor[colorCount];
        for (var i = 0; i < colorCount; ++i) {
          colors[i] = GxAttributeUtil.ReadColor(br, colorDataType);
        }
      }

      private void WriteColorArray_(ArrayFormat Format, IBinaryWriter bw) {
        var colorIndex = Format.ArrayType - GxVertexAttribute.Color0;
        var colorDataType = (GxColorComponentType) Format.DataType;
        foreach (var color in this.Colors[colorIndex]) {
          GxAttributeUtil.WriteColor(bw, color, colorDataType);
        }
      }
    }
  }
}