using System.Text;
using schema.binary;

namespace shockwave3d.schema.w3d;

public sealed class ShaderBlockData : INamedBlockData {
  public BlockType Type => BlockType.SHADER;

  public string Name { get; set; } = string.Empty;
  public uint Attributes { get; set; }
  public uint Unknown { get; set; }
  public string MaterialName { get; set; } = string.Empty;
  public string? TextureName { get; set; }
  public byte[] TrailingBytes { get; set; } = [];

  public void Read(IBinaryReader br) {
    this.Name = ReadU16String_(br);
    this.Attributes = br.ReadUInt32();
    this.Unknown = br.ReadUInt32();
    this.MaterialName = ReadU16String_(br);

    if (!br.Eof) {
      uint texCount = (this.Attributes >> 16) & 0xFF;
      if (texCount > 0) {
        this.TextureName = ReadU16String_(br);
      }

      if (!br.Eof) {
        this.TrailingBytes = br.ReadBytes((int) (br.Length - br.Position));
      }
    }
  }

  public void Write(IBinaryWriter ew) {
    WriteU16String_(ew, this.Name);
    ew.WriteUInt32(this.Attributes);
    ew.WriteUInt32(this.Unknown);
    WriteU16String_(ew, this.MaterialName);
    if (this.TextureName != null) {
      WriteU16String_(ew, this.TextureName);
    }
    if (this.TrailingBytes.Length > 0) {
      ew.WriteBytes(this.TrailingBytes);
    }
  }

  private static string ReadU16String_(IBinaryReader br) {
    ushort len = br.ReadUInt16();
    byte[] bytes = br.ReadBytes(len);
    return Encoding.ASCII.GetString(bytes);
  }

  private static void WriteU16String_(IBinaryWriter bw, string value) {
    byte[] bytes = Encoding.ASCII.GetBytes(value);
    bw.WriteUInt16((ushort) bytes.Length);
    bw.WriteBytes(bytes);
  }
}
