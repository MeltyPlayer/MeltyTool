using System;
using System.Collections.Generic;
using System.Numerics;

using fin.math;
using fin.schema;
using fin.schema.color;
using fin.util.enums;

using gx;

using schema.binary;
using schema.binary.attributes;

namespace pikmin1.schema.mod;
////////////////////////////////////////////////////////////////////
// NOTE: the names of the classes are taken directly from sysCore //
// with the exception of unknowns (_Unk)                          //
////////////////////////////////////////////////////////////////////
// Also, I am using signed types because I am unsure whether or   //
// not negative values are needed                                 //
////////////////////////////////////////////////////////////////////
// PCI = PolygonColourInfo                                        //
// TXD = TextureData                                              //
// TEV = TextureEnvironment                                       //
// TCR = Texture Environment (TEV) Colour Register                //
////////////////////////////////////////////////////////////////////

[BinarySchema]
public sealed partial class KeyInfoU8 : IBinaryConvertible {
  public byte Frame = 0;

  [Unknown]
  public byte unknownA = 0;

  [Unknown]
  public ushort unknownB = 0;

  public float StartValue = 0;
  public float EndValue = 0;

  public new string? ToString()
    => $"{this.Frame} {this.StartValue} {this.EndValue}";
}

[BinarySchema]
public sealed partial class KeyInfoF32 : IBinaryConvertible {
  [Unknown]
  public float Value = 0;

  [Unknown]
  public float InTangent = 0;

  [Unknown]
  public float OutTangent = 0;

  public new string? ToString()
    => $"{this.Value} {this.InTangent} {this.OutTangent}";
}

[BinarySchema]
public sealed partial class KeyInfoS10 : IBinaryConvertible {
  public short Frame = 0;

  public readonly short padding = 0; // TODO: Is this right?

  public float StartValue = 0;
  public float EndValue = 0;

  public new string? ToString()
    => $"{this.Frame} {this.StartValue} {this.EndValue}";
};

[BinarySchema]
public sealed partial class ColorAnimationInfo : IBinaryConvertible {
  [Unknown]
  public int Index = 0;

  public readonly KeyInfoU8 R = new();
  public readonly KeyInfoU8 G = new();
  public readonly KeyInfoU8 B = new();
}

[BinarySchema]
public sealed partial class AlphaAnimationInfo : IBinaryConvertible {
  [Unknown]
  public int Index = 0;

  public readonly KeyInfoU8 A = new();
}

[BinarySchema]
public sealed partial class PolygonColorInfo
    : IBinaryConvertible, IEquatable<PolygonColorInfo> {
  public Rgba32 DiffuseColour { get; set; }

  [Unknown]
  public int AnimationLength = 0;

  [Unknown]
  public float AnimationSpeed = 0;

  [Unknown]
  [ElementCount<uint>]
  public ColorAnimationInfo[] ColorAnimationInfo;

  [Unknown]
  [ElementCount<uint>]
  public AlphaAnimationInfo[] AlphaAnimationInfo;

  public bool Equals(PolygonColorInfo? other) {
    if (ReferenceEquals(null, other)) {
      return false;
    }

    if (ReferenceEquals(this, other)) {
      return true;
    }

    return this.DiffuseColour.Equals(other.DiffuseColour) &&
           this.AnimationLength == other.AnimationLength &&
           this.AnimationSpeed.Equals(other.AnimationSpeed);
  }

  public override bool Equals(object? obj) {
    if (ReferenceEquals(null, obj)) {
      return false;
    }

    if (ReferenceEquals(this, obj)) {
      return true;
    }

    if (obj.GetType() != this.GetType()) {
      return false;
    }

    return this.Equals((PolygonColorInfo) obj);
  }

  public override int GetHashCode() {
    return HashCode.Combine(this.DiffuseColour,
                            this.AnimationLength,
                            this.AnimationSpeed,
                            this.ColorAnimationInfo,
                            this.AlphaAnimationInfo);
  }
}

[BinarySchema]
public sealed partial record LightingInfo : IBinaryConvertible {
  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  public partial struct LightingFlags : IBinaryConvertible {
    [Bits(1)]
    public partial bool LightingEnabledForColor0 { get; set; }

    [Bits(1)]
    public partial bool LightingEnabledForColor1 { get; set; }

    [Bits(1)]
    public partial bool LightingEnabledForAlpha0 { get; set; }

    [Bits(2)]
    public partial GxDiffuseFunction DiffuseFunctionForColor0 { get; set; }

    [Bits(2)]
    public partial GxDiffuseFunction DiffuseFunctionForAlpha0 { get; set; }

    [Bits(2)]
    public partial GxDiffuseFunction DiffuseFunctionForColor1 { get; set; }

    [Bits(1)]
    public partial GxColorSrc AmbientColorSrcForColor0 { get; set; }

    [Bits(1)]
    public partial GxColorSrc AmbientColorSrcForAlpha0 { get; set; }

    [Bits(1)]
    public partial GxColorSrc MaterialColorSrcForColor0 { get; set; }

    [Bits(1)]
    public partial GxColorSrc MaterialColorSrcForAlpha0 { get; set; }
  }

  public LightingFlags Flags { get; set; }

  [Ignore]
  public bool LightingEnabledForColor0 => this.Flags.LightingEnabledForColor0;

  [Ignore]
  public bool LightingEnabledForColor1 => this.Flags.LightingEnabledForColor1;

  [Ignore]
  public bool LightingEnabledForAlpha0 => this.Flags.LightingEnabledForAlpha0;

  [Ignore]
  public GxDiffuseFunction DiffuseFunctionForColor0
    => this.Flags.DiffuseFunctionForColor0;

  [Ignore]
  public GxDiffuseFunction DiffuseFunctionForAlpha0
    => this.Flags.DiffuseFunctionForAlpha0;

  [Ignore]
  public GxDiffuseFunction DiffuseFunctionForColor1
    => this.Flags.DiffuseFunctionForColor1;

  [Ignore]
  public GxColorSrc AmbientColorSrcForColor0
    => this.Flags.AmbientColorSrcForColor0;

  [Ignore]
  public GxColorSrc AmbientColorSrcForAlpha0
    => this.Flags.AmbientColorSrcForAlpha0;

  [Ignore]
  public GxColorSrc MaterialColorSrcForColor0
    => this.Flags.MaterialColorSrcForColor0;

  [Ignore]
  public GxColorSrc MaterialColorSrcForAlpha0
    => this.Flags.MaterialColorSrcForAlpha0;

  [Unknown]
  public float unknown2 = 0;
}

[Flags]
public enum PeInfoFlags : int {
  ENABLED = 1
}

[BinarySchema]
public sealed partial record PeInfo : IBinaryConvertible {
  [BitFieldSchema<uint>]
  public partial struct AlphaCompareFunctionBits : IBinaryConvertible {
    [Bits(4)]
    public partial GxCompareType CompareType0 { get; set; }

    [Bits(8)]
    public partial float Reference0 { get; set; }

    [PadBits(4)]
    [Bits(4)]
    public partial GxAlphaOp AlphaCompareOp { get; set; }

    [Bits(4)]
    public partial GxCompareType CompareType1 { get; set; }

    [Bits(8)]
    public partial float Reference1 { get; set; }
  }

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  public partial struct ZModeBits : IBinaryConvertible {
    [Bits(1)]
    public partial bool Enable { get; set; }

    [Bits(1)]
    public partial bool WriteNewIntoBuffer { get; set; }

    [PadBits(6)]
    [Bits(8)]
    public partial GxCompareType DepthCompareType { get; set; }
  }

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  public partial struct BlendModeBits : IBinaryConvertible {
    [Bits(4)]
    public partial GxBlendMode BlendMode { get; set; }

    [Bits(4)]
    public partial GxBlendFactor SrcFactor { get; set; }

    [Bits(4)]
    public partial GxBlendFactor DstFactor { get; set; }

    [Bits(4)]
    public partial GxLogicOp LogicOp { get; set; }
  }

  public PeInfoFlags Flags = 0;

  public AlphaCompareFunctionBits AlphaCompareFunction { get; set; }

  [Ignore]
  public GxCompareType CompareType0 => this.AlphaCompareFunction.CompareType0;

  [Ignore]
  public float Reference0 => this.AlphaCompareFunction.Reference0;

  [Ignore]
  public GxAlphaOp AlphaCompareOp => this.AlphaCompareFunction.AlphaCompareOp;

  [Ignore]
  public GxCompareType CompareType1 => this.AlphaCompareFunction.CompareType1;

  [Ignore]
  public float Reference1 => this.AlphaCompareFunction.Reference1;


  public ZModeBits ZMode;

  [Ignore]
  public bool Enable => this.ZMode.Enable;

  [Ignore]
  public bool WriteNewIntoBuffer => this.ZMode.WriteNewIntoBuffer;

  [Ignore]
  public GxCompareType DepthCompareType => this.ZMode.DepthCompareType;

  public BlendModeBits BlendModeInfo { get; set; }

  [Ignore]
  public GxBlendMode BlendMode => this.BlendModeInfo.BlendMode;

  [Ignore]
  public GxBlendFactor SrcFactor => this.BlendModeInfo.SrcFactor;

  [Ignore]
  public GxBlendFactor DstFactor => this.BlendModeInfo.DstFactor;

  [Ignore]
  public GxLogicOp LogicOp => this.BlendModeInfo.LogicOp;
};

[BinarySchema]
public sealed partial class TextureAnimationData : IBinaryConvertible {
  public int Frame = 0;
  public KeyInfoF32 X { get; } = new();
  public KeyInfoF32 Y { get; } = new();
  public KeyInfoF32 Z { get; } = new();
}

[BinarySchema]
public sealed partial class TextureData
    : IBinaryConvertible, IEquatable<TextureData> {
  public int TexAttrIndex = 0;

  [IntegerFormat<ushort>]
  public GxWrapMode WrapModeS { get; set; }

  [IntegerFormat<ushort>]
  public GxWrapMode WrapModeT { get; set; }

  [Unknown]
  public byte unknown4 = 0;

  [Unknown]
  public byte unknown5 = 0;

  [Unknown]
  public byte unknown6 = 0;

  [Unknown]
  public byte unknown7 = 0;

  [Unknown]
  public uint TextureMatrixIdx = 0;

  public int AnimationLength = 0;
  public float AnimationSpeed = 0;

  public Vector2 Scale { get; private set; }
  public float Rotation = 0;
  public Vector2 Translation { get; private set; }
  public Vector2 Center { get; private set; }

  [ElementCount<uint>]
  public TextureAnimationData[] ScaleAnimationData;

  [ElementCount<uint>]
  public TextureAnimationData[] RotationAnimationData;

  [ElementCount<uint>]
  public TextureAnimationData[] TranslationAnimationData;

  public bool Equals(TextureData? other) {
    if (ReferenceEquals(null, other)) {
      return false;
    }

    if (ReferenceEquals(this, other)) {
      return true;
    }

    return this.TexAttrIndex == other.TexAttrIndex &&
           this.WrapModeS == other.WrapModeS &&
           this.WrapModeT == other.WrapModeT &&
           this.unknown4 == other.unknown4 &&
           this.unknown5 == other.unknown5 &&
           this.unknown6 == other.unknown6 &&
           this.unknown7 == other.unknown7 &&
           this.TextureMatrixIdx == other.TextureMatrixIdx &&
           this.AnimationLength == other.AnimationLength &&
           this.AnimationSpeed.Equals(other.AnimationSpeed) &&
           this.Scale.Equals(other.Scale) &&
           this.Rotation.Equals(other.Rotation) &&
           this.Translation.Equals(other.Translation) &&
           this.Center.Equals(other.Center);
  }

  public override bool Equals(object? obj) {
    if (ReferenceEquals(null, obj)) {
      return false;
    }

    if (ReferenceEquals(this, obj)) {
      return true;
    }

    if (obj.GetType() != this.GetType()) {
      return false;
    }

    return this.Equals((TextureData) obj);
  }

  public override int GetHashCode() {
    var hashCode = new HashCode();
    hashCode.Add(this.TexAttrIndex);
    hashCode.Add(this.WrapModeS);
    hashCode.Add(this.WrapModeT);
    hashCode.Add(this.unknown4);
    hashCode.Add(this.unknown5);
    hashCode.Add(this.unknown6);
    hashCode.Add(this.unknown7);
    hashCode.Add(this.TextureMatrixIdx);
    hashCode.Add(this.AnimationLength);
    hashCode.Add(this.AnimationSpeed);
    hashCode.Add(this.Scale);
    hashCode.Add(this.Rotation);
    hashCode.Add(this.Translation);
    hashCode.Add(this.Center);
    hashCode.Add(this.TranslationAnimationData);
    hashCode.Add(this.RotationAnimationData);
    hashCode.Add(this.ScaleAnimationData);
    return hashCode.ToHashCode();
  }
}

public sealed class MaterialContainer {
  public readonly List<Material> materials = [];
  public readonly List<TEVInfo> texEnvironments = [];
}

[Flags]
public enum MaterialFlags : uint {
  ENABLED = 0x1,
  OPAQUE = 0x100,
  ALPHA_CLIP = 0x200,
  TRANSPARENT_BLEND = 0x400,
  INVERT_SPECIAL_BLEND = 0x8000,
  HIDDEN = 0x10000,
}

public record Material : IBinaryConvertible {
  public MaterialFlags flags = 0;

  [Unknown]
  public int unknown1 = 0;

  public uint TevGroupId = 0;
  public readonly PolygonColorInfo ColorInfo = new();
  public LightingInfo? LightingInfo { get; private set; }
  public readonly PeInfo peInfo = new();
  public readonly TextureInfo texInfo = new();

  public void Read(IBinaryReader br) {
    this.flags = (MaterialFlags) br.ReadUInt32();
    this.unknown1 = br.ReadInt32();
    this.ColorInfo.DiffuseColour.Read(br);

    if (this.flags.CheckFlag(MaterialFlags.ENABLED)) {
      this.TevGroupId = br.ReadUInt32();
      this.ColorInfo.Read(br);
      this.LightingInfo = br.ReadNew<LightingInfo>();
      this.peInfo.Read(br);
      this.texInfo.Read(br);
    }
  }

  public void Write(IBinaryWriter bw) {
    throw new NotImplementedException();
  }

  public override string ToString()
    => $"[{this.flags}] --> lightingFlags:{this.LightingInfo.Flags.RawValue}, peFlags:{this.peInfo.Flags}, writeDepth:{this.peInfo.WriteNewIntoBuffer}, priority:{this.unknown1}";
}

[BinarySchema]
public sealed partial class TextureInfo : IBinaryConvertible, IEquatable<TextureInfo> {
  [Unknown]
  public int unknown1 = 0;

  [Unknown]
  public Vector3 unknown2;

  [Unknown]
  [ElementCount<uint>]
  public TexGenData[] TexGenData = [];

  [ElementCount<uint>]
  public TextureData[] TexturesInMaterial = [];

  public bool Equals(TextureInfo? other) {
    if (ReferenceEquals(null, other)) {
      return false;
    }

    if (ReferenceEquals(this, other)) {
      return true;
    }

    return this.unknown1 == other.unknown1 &&
           this.unknown2.Equals(other.unknown2) &&
           this.TexGenData.SequenceEqual(other.TexGenData) &&
           this.TexturesInMaterial.SequenceEqual(other.TexturesInMaterial);
  }

  public override bool Equals(object? obj) {
    if (ReferenceEquals(null, obj)) {
      return false;
    }

    if (ReferenceEquals(this, obj)) {
      return true;
    }

    if (obj.GetType() != this.GetType()) {
      return false;
    }

    return this.Equals((TextureInfo) obj);
  }

  public override int GetHashCode() {
    return HashCode.Combine(this.unknown1,
                            this.unknown2,
                            this.TexGenData,
                            this.TexturesInMaterial);
  }
}

[BinarySchema]
public sealed partial record TexGenData : IBinaryConvertible {
  public GxTexCoord TexCoordId = 0;
  public GxTexGenType TexGenType = 0;
  public GxTexGenSrc TexGenSrc { get; set; }

  public byte TexMatrix = 0;
}

[BinarySchema]
public sealed partial class TEVInfo : IBinaryConvertible {
  [ElementCount(3)]
  public TEVColReg[] ColorRegisters { get; set; }

  [ElementCount(4)]
  public Rgba32[] KonstColors { get; set; }

  [ElementCount<uint>]
  public TEVStage[] TevStages;
}

[BinarySchema]
public sealed partial class TEVColReg : IBinaryConvertible {
  [Unknown]
  public readonly RgbaS10 Color = new();

  [Unknown]
  public int unknown2 = 0;

  [Unknown]
  public float unknown3 = 0;

  [Unknown]
  [ElementCount<uint>]
  public TCR_Unk1[] unknown4;

  [Unknown]
  [ElementCount<uint>]
  public TCR_Unk2[] unknown5;

  public override string ToString() => $"TEVColReg({this.Color})";
}

[BinarySchema]
public sealed partial class TCR_Unk1 : IBinaryConvertible {
  [Unknown]
  public int unknown1 = 0;

  [Unknown]
  public readonly KeyInfoS10 unknown2 = new();

  [Unknown]
  public readonly KeyInfoS10 unknown3 = new();

  [Unknown]
  public readonly KeyInfoS10 unknown4 = new();

  public new string? ToString()
    => $"\t\t\tUNK1: {this.unknown1}\n" +
       $"\t\t\tUNK2: {this.unknown2}\n" +
       $"\t\t\tUNK3: {this.unknown3}\n" +
       $"\t\t\tUNK4: {this.unknown4}\n";
}

[BinarySchema]
public sealed partial class TCR_Unk2 : IBinaryConvertible {
  [Unknown]
  public int unknown1 = 0;

  [Unknown]
  public readonly KeyInfoS10 unknown2 = new();
}

[BinarySchema]
public sealed partial class TEVStage : IBinaryConvertible {
  [Unknown]
  public byte Unknown = 0;

  public GxTexCoord TexCoord { get; set; }
  public GxTexMap TexMap { get; set; }

  public GxColorChannel ColorChannel { get; set; }

  public GxKonstColorSel KonstColorSelection { get; set; }
  public GxKonstAlphaSel KonstAlphaSelection { get; set; }

  [PadStart(2)]
  public ColorCombiner ColorCombiner { get; } = new();
  public AlphaCombiner AlphaCombiner { get; } = new();
}

[BinarySchema]
public sealed partial class ColorCombiner : IBinaryConvertible {
  public GxCc colorA = 0;
  public GxCc colorB = 0;
  public GxCc colorC = 0;
  public GxCc colorD = 0;

  public TevOp colorOp = 0;
  public TevBias colorBias = 0;
  public TevScale colorScale = 0;

  [IntegerFormat<byte>]
  public bool colorClamp;

  public ColorRegister colorRegister = 0;

  [Unknown]
  public byte unknown10 = 0;

  [Unknown]
  public byte unknown11 = 0;

  [Unknown]
  public byte unknown12 = 0;
}

[BinarySchema]
public sealed partial class AlphaCombiner : IBinaryConvertible {
  public GxCa alphaA = 0;
  public GxCa alphaB = 0;
  public GxCa alphaC = 0;
  public GxCa alphaD = 0;

  public TevOp alphaOp = 0;
  public TevBias alphaBias = 0;
  public TevScale alphaScale = 0;

  [IntegerFormat<byte>]
  public bool alphaClamp;

  public ColorRegister alphaRegister = 0;

  [Unknown]
  public byte unknown10 = 0;

  [Unknown]
  public byte unknown11 = 0;

  [Unknown]
  public byte unknown12 = 0;
}