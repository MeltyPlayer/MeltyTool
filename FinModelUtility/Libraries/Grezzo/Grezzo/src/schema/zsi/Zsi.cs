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
public partial struct ZsiCommand : IBinaryDeserializable {
  public uint Cmd0 { get; set; }
  public uint Cmd1 { get; set; }

  [Ignore]
  public ZsiSectionType SectionType => (ZsiSectionType) (this.Cmd0 & 0xFF);
}

[BinarySchema]
[BasePositionScope]
public sealed partial class ZsiBody : IBinaryDeserializable {
  private readonly string magic_ = "ZSI";
  public byte Version { get; set; }

  [CharCount(12)]
  public string Name { get; set; }

  [UntilPredicate(nameof(IsEndCommand_))]
  private ZsiCommand[] commands_;

  private static bool IsEndCommand_(ZsiCommand cmd)
    => cmd.SectionType == ZsiSectionType.END;

  [Ignore]
  public List<MeshHeader> MeshHeaders { get; } = [];

  [Ignore]
  public List<IEnvironmentSettings> EnvironmentSettings { get; } = [];

  [Ignore]
  public List<string> RoomFileNames { get; } = [];

  [RLogic]
  private void ReadSections_(IBinaryReader br) {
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
}