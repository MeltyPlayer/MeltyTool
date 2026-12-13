using System.Collections.Generic;
using System.IO;

using fin.compression;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.zsi;

public sealed class Zsi : IBinaryConvertible {
  private readonly ZsiBody body_ = new();

  public byte Version => this.body_.Version;
  public string Name => this.body_.Name;

  public List<MeshHeader> MeshHeaders => this.body_.MeshHeaders;
  public List<IEnvironmentSettings> EnvironmentSettings
    => this.body_.EnvironmentSettings;
  public List<string> RoomFileNames => this.body_.RoomFileNames;

  public void Read(IBinaryReader br) {
    if (new LzssDecompressor().TryToDecompress(br, out var decompressed)) {
      using var decompressedBr =
          new SchemaBinaryReader(new MemoryStream(decompressed!), br.Endianness);
      this.body_.Read(decompressedBr);
    } else {
      this.body_.Read(br);
    }
  }

  public void Write(IBinaryWriter bw) => this.body_.Write(bw);
}

[BinarySchema]
public partial struct ZsiCommand : IBinaryConvertible {
  public uint Cmd0 { get; set; }
  public uint Cmd1 { get; set; }

  [Ignore]
  public ZsiSectionType SectionType => (ZsiSectionType) (this.Cmd0 & 0xFF);
}

[BinarySchema]
[BasePositionScope]
[ProvideToContext]
public sealed partial class ZsiBody : IBinaryConvertible {
  private readonly string magic_ = "ZSI";
  public byte Version { get; set; }

  [CharCount(12)]
  public string Name { get; set; }

  [Ignore]
  private ZsiCommand[] commands_ = [];

  [Ignore]
  public List<MeshHeader> MeshHeaders { get; } = [];

  [Ignore]
  public List<IEnvironmentSettings> EnvironmentSettings { get; } = [];

  [Ignore]
  public List<string> RoomFileNames { get; } = [];

  [RLogic]
  private void ReadSections_(IBinaryReader br) {
    var commands = new List<ZsiCommand>();
    while (true) {
      var cmd = br.ReadNew<ZsiCommand>();
      if (cmd.SectionType == ZsiSectionType.END) {
        commands.Add(cmd);
        break;
      }

      commands.Add(cmd);
    }

    this.commands_ = [.. commands];

    var isMm3d = this.Version > 1;

    this.MeshHeaders.Clear();
    this.EnvironmentSettings.Clear();
    this.RoomFileNames.Clear();
    foreach (var cmd in this.commands_) {
      var cmd0 = cmd.Cmd0;
      var cmd1 = cmd.Cmd1;
      switch (cmd.SectionType) {
        case ZsiSectionType.MESH_HEADER: {
          this.MeshHeaders.Add(br.ScopedReadAt(cmd1, br.ReadNew<MeshHeader>));
          break;
        }
        case ZsiSectionType.ENVIRONMENT_SETTINGS: {
          var count = (cmd0 >> 8) & 0xFF;

          br.ScopedReadAt(cmd1, () => {
            for (var i = 0; i < count; ++i) {
              var environmentSettings = isMm3d
                  ? (IEnvironmentSettings) br.ReadNew<EnvironmentSettingsMm3d>()
                  : br.ReadNew<EnvironmentSettingsOot3d>();
              this.EnvironmentSettings.Add(environmentSettings);
            }
          });

          break;
        }
        case ZsiSectionType.ROOMS: {
          var count = (cmd0 >> 8) & 0xFF;
          var roomStringLength = isMm3d ? 0x34 : 0x44;

          br.ScopedReadAt(cmd1, () => {
            for (var i = 0; i < count; ++i) {
              this.RoomFileNames.Add(br.ReadString(roomStringLength));
            }
          });

          break;
        }
      }
    }
  }

  [WLogic]
  private void WriteSections_(IBinaryWriter bw) {
    var isMm3d = this.Version > 1;
    var roomStringLength = isMm3d ? 0x34 : 0x44;

    var meshLabels = new Queue<WriterLabel>();
    var envLabels = new Queue<WriterLabel>();
    var roomLabels = new Queue<WriterLabel>();

    foreach (var cmd in this.commands_) {
      switch (cmd.SectionType) {
        case ZsiSectionType.MESH_HEADER: {
          var label = bw.CreateLabel();
          meshLabels.Enqueue(label);
          bw.WriteUInt32(cmd.Cmd0);
          bw.WritePointerToLabel(IntegerType.UInt32, label);
          break;
        }
        case ZsiSectionType.ENVIRONMENT_SETTINGS: {
          var label = bw.CreateLabel();
          envLabels.Enqueue(label);
          bw.WriteUInt32((cmd.Cmd0 & 0xFFFF00FFu) |
                         ((uint) this.EnvironmentSettings.Count << 8));
          bw.WritePointerToLabel(IntegerType.UInt32, label);
          break;
        }
        case ZsiSectionType.ROOMS: {
          var label = bw.CreateLabel();
          roomLabels.Enqueue(label);
          bw.WriteUInt32((cmd.Cmd0 & 0xFFFF00FFu) |
                         ((uint) this.RoomFileNames.Count << 8));
          bw.WritePointerToLabel(IntegerType.UInt32, label);
          break;
        }
        default: {
          cmd.Write(bw);
          break;
        }
      }
    }

    foreach (var meshHeader in this.MeshHeaders) {
      bw.Align(4);
      if (meshLabels.Count > 0) {
        bw.MarkLabel(meshLabels.Dequeue());
      }

      meshHeader.Write(bw);
    }

    if (this.EnvironmentSettings.Count > 0) {
      bw.Align(4);
      if (envLabels.Count > 0) {
        bw.MarkLabel(envLabels.Dequeue());
      }

      foreach (var env in this.EnvironmentSettings) {
        env.Write(bw);
      }
    }

    if (this.RoomFileNames.Count > 0) {
      bw.Align(4);
      if (roomLabels.Count > 0) {
        bw.MarkLabel(roomLabels.Dequeue());
      }

      foreach (var room in this.RoomFileNames) {
        bw.WriteStringWithExactByteCount(room, roomStringLength);
      }
    }
  }
}