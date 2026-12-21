// Decompiled with JetBrains decompiler
// Type: MKDS_Course_Modifier.G3D_Binary_File_Format.DataBlockHeader
// Assembly: MKDS Course Modifier, Version=4.0.0.0, Culture=neutral, PublicKeyToken=null
// MVID: DAEF8B62-698B-42D0-BEDD-3770EB8C9FE8
// Assembly location: R:\Documents\CSharpWorkspace\Pikmin2Utility\MKDS Course Modifier\MKDS Course Modifier.exe

using schema.binary;
using schema.binary.attributes;


namespace jsystem.G3D_Binary_File_Format;

[BinarySchema]
public sealed partial class DataBlockHeader : IBinaryConvertible {
  [CharCount(4)]
  public string kind;

  public uint size;

  public DataBlockHeader() {}

  public DataBlockHeader(IBinaryReader br, string Signature, out bool OK) {
    this.kind = br.ReadString(4);
    if (this.kind != Signature) {
      OK = false;
    } else {
      this.size = br.ReadUInt32();
      OK = true;
    }
  }

  public DataBlockHeader(string kind, uint size) {
    this.kind = kind;
    this.size = size;
  }
}