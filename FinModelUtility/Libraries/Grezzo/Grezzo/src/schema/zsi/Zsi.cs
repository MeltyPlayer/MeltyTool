using System.Collections.Generic;
using System.IO;

using fin.compression;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.zsi;

public sealed class Zsi : IBinaryDeserializable {
  public byte Version { get; private set; }
  public string Name { get; private set; }

  public List<MeshHeader> MeshHeaders { get; private set; }
  public List<IEnvironmentSettings> EnvironmentSettings { get; private set; }
  public List<string> RoomFileNames { get; private set; }

  public void Read(IBinaryReader br) {
    var body = new LzssDecompressor().TryToDecompress(br, out var decompressed)
        ? new SchemaBinaryReader(new MemoryStream(decompressed!), br.Endianness)
              .ReadNew<ZsiBody>()
        : br.ReadNew<ZsiBody>();

    this.Version = body.Version;
    this.Name = body.Name;
    this.MeshHeaders = body.MeshHeaders;
    this.EnvironmentSettings = body.EnvironmentSettings;
    this.RoomFileNames = body.RoomFileNames;
  }
}

[BinarySchema]
[PositionScope]
public sealed partial class ZsiBody : IBinaryDeserializable {
  private readonly string magic_ = "ZSI";
  public byte Version { get; set; }

  [StringLength(12)]
  public string Name { get; set; }

  [Ignore]
  public List<MeshHeader> MeshHeaders { get; } = [];

  [Ignore]
  public List<IEnvironmentSettings> EnvironmentSettings { get; } = [];

  [Ignore]
  public List<string> RoomFileNames { get; } = [];

  [ReadLogic]
  private void ReadSections_(IBinaryReader br) {
    var isMm3d = this.Version > 1;

    var commands = new List<(ZsiSectionType cmdType, uint cmd0, uint cmd1)>();
    while (true) {
      var cmd0 = br.ReadUInt32();
      var cmd1 = br.ReadUInt32();
      var cmdType = (ZsiSectionType) (cmd0 & 0xFF);

      commands.Add((cmdType, cmd0, cmd1));

      if (cmdType == ZsiSectionType.END) {
        break;
      }
    }

    this.MeshHeaders.Clear();
    this.EnvironmentSettings.Clear();
    this.RoomFileNames.Clear();
    foreach (var (cmdType, cmd0, cmd1) in commands) {
      switch (cmdType) {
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
}