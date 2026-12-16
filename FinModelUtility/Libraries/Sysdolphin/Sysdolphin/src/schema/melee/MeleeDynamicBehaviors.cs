using System.Numerics;

using schema.binary;

namespace sysdolphin.schema.melee;

/// <summary>
///   Fighter dynamics chains from Pl*.dat (ftData +0x2c, ftdynamics.c 0x8009cf84
///   and lbDynamics 0x80011710 in SSBM main.dol).
/// </summary>
public sealed class MeleeDynamicBehaviors : IBinaryDeserializable {
  public IReadOnlyList<MeleeDynamicChain> Chains { get; private set; } = [];

  public void Read(IBinaryReader br) {
    var count = br.ReadUInt32();
    var entriesOffset = br.ReadUInt32();
    if (count == 0 ||
        count > 32 ||
        entriesOffset == 0 ||
        entriesOffset + count * 24 > br.Length) {
      this.Chains = [];
      return;
    }

    var chains = new MeleeDynamicChain[count];
    br.ScopedReadAt(entriesOffset, () => {
      for (var i = 0; i < count; i++) {
        chains[i] = br.ReadNew<MeleeDynamicChain>();
      }
    });
    this.Chains = chains;
  }
}

public sealed class MeleeDynamicChain : IBinaryDeserializable {
  public int RootBoneIndex { get; private set; }
  public uint BoneParamsOffset { get; private set; }
  public uint BoneCount { get; private set; }
  public float Unk0 { get; private set; }
  public float Unk1 { get; private set; }
  public float Unk2 { get; private set; }

  public IReadOnlyList<MeleeDynamicBoneParam> BoneParams { get; private set; } = [];

  public void Read(IBinaryReader br) {
    this.RootBoneIndex = br.ReadInt32();
    this.BoneParamsOffset = br.ReadUInt32();
    this.BoneCount = br.ReadUInt32();
    this.Unk0 = br.ReadSingle();
    this.Unk1 = br.ReadSingle();
    this.Unk2 = br.ReadSingle();

    if (this.BoneCount == 0 ||
        this.BoneCount > 32 ||
        this.BoneParamsOffset == 0 ||
        this.BoneParamsOffset + this.BoneCount * 60 > br.Length) {
      this.BoneParams = [];
      return;
    }

    var boneParams = new MeleeDynamicBoneParam[this.BoneCount];
    br.ScopedReadAt(this.BoneParamsOffset, () => {
      for (var i = 0; i < this.BoneCount; i++) {
        boneParams[i] = br.ReadNew<MeleeDynamicBoneParam>();
      }
    });
    this.BoneParams = boneParams;
  }
}

[BinarySchema]
public sealed partial class MeleeDynamicBoneParam : IBinaryDeserializable {
  public float Inertia { get; set; }
  public float RotRigidity { get; set; }
  public Vector3 RestRotationRadians { get; set; }
  public float Unk14 { get; set; }
  public float MaxAngle { get; set; }
  public Vector3 MaxRotationRadians { get; set; }
  public Vector3 MinRotationRadians { get; set; }
  public float Drag { get; set; }
  public float Gravity { get; set; }
}

