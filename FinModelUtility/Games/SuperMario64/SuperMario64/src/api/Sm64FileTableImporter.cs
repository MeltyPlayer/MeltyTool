using System.Buffers.Binary;
using System.IO;
using System.Security.Cryptography;
using System.Text;

using f3dzex2.displaylist;
using f3dzex2.displaylist.opcodes;
using f3dzex2.image;
using f3dzex2.io;

using fin.archives;
using fin.io;

using schema.binary;

using sm64.LevelInfo;
using sm64.memory;
using sm64.schema;
using sm64.scripts;
using sm64.scripts.geo;
using sm64.Scripts;

namespace sm64.api;

public sealed record Sm64RomFileBundle(
    IReadOnlyTreeFile MainFile,
    IReadOnlyTreeFile MarioAnimationsCsvFile)
    : ISimpleArchiveFileBundle {
  public IEnumerable<IReadOnlyStandaloneFile> Files
    => [this.MainFile, this.MarioAnimationsCsvFile];
}

public sealed class Sm64FileTableImporter
    : BSimpleArchiveImporter<Sm64RomFileBundle> {
  private const uint MARIO_GEO_SEGMENTED_ADDRESS_ = 0x17002DD4u;
  private const uint MARIO_ANIM_DMA_TABLE_OFFSET_ = 0x4EC000u;

  private static readonly HashSet<byte> GLOBAL_SEGMENTS_ = [
      0x02, 0x03, 0x04, 0x08, 0x0F, 0x13, 0x15, 0x16, 0x17,
  ];

  protected override void BuildHierarchyAndGetFileStream(
      Sm64RomFileBundle bundle,
      ISet<IReadOnlyStandaloneFile> fileSet,
      ISimpleArchiveDirectory builderRoot,
      out Stream baseStream,
      out Stream readStream) {
    baseStream = readStream = bundle.MainFile.OpenRead();

    byte[] romBytes;
    using (var ms = new MemoryStream((int) readStream.Length)) {
      readStream.CopyTo(ms);
      romBytes = ms.ToArray();
    }
    readStream.Position = 0;

    var rom = new ROM { Filepath = bundle.MainFile.FullPath };
    rom.readFromBytes(romBytes);
    if (rom.Region != ROM_Region.NORTH_AMERICA) {
      throw new NotSupportedException(
          $"Only NORTH_AMERICA SM64 ROMs are currently supported (found {rom.Region}).");
    }

    var constants = rom.LocalMemoryConstants;
    var presetTables = Sm64PresetTables.FromRomBytes(rom.Bytes, constants);
    var metadata = Sm64Metadata.LoadForRegion(rom.Region);

    builderRoot.AddJsonFile(
        "common/manifest.json",
        new Sm64ExtractionManifest {
            Version = Sm64ExtractionManifest.CURRENT_VERSION,
            Region = rom.Region,
            RomType = rom.Type,
            MacroPresetTableOffset = constants.MacroPresetTable,
            SpecialPresetTableOffset = constants.SpecialPresetTable,
            Segment15Start = constants.Segment15.OffsetInRom,
            Segment15End = constants.Segment15.OffsetInRom + constants.Segment15.Length,
            Segment02Start = constants.Segment2.OffsetInRom,
            Segment02End = constants.Segment2.OffsetInRom + constants.Segment2.Length,
        });
    builderRoot.AddFile("common/macro_presets.bin", presetTables.MacroPresetBytes);
    builderRoot.AddFile("common/special_presets.bin", presetTables.SpecialPresetBytes);

    var romSegmentSource = new RomSm64SegmentSource(rom);
    var writtenChunks = new Dictionary<(byte seg, uint start, uint end), Sm64SegmentChunkRef>();
    var emittedModelKeys = new HashSet<string>();
    var usedGlobalModelNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    var seg15End = constants.Segment15.OffsetInRom + constants.Segment15.Length;
    var seg02End = constants.Segment2.OffsetInRom + constants.Segment2.Length;

    foreach (var levelId in Enum.GetValues<LevelId>()
                                .OrderBy(l => l.ToString(), StringComparer.Ordinal)) {
      var levelChunks = new List<Sm64SegmentChunkRef>();
      var levelChunkBySegment = new Dictionary<byte, Sm64SegmentChunkRef>();

      var recordingSource = new RecordingSegmentSource(
          romSegmentSource,
          (seg, start, end, isComp, data) => {
            var key = (seg, start, end);
            if (!writtenChunks.TryGetValue(key, out var chunkRef)) {
              var relPath = $"segments/seg_{seg:X2}_{start:X6}.bin";
              builderRoot.AddFile(relPath, data);
              chunkRef = new Sm64SegmentChunkRef {
                  Segment = seg,
                  RomStart = start,
                  RomEnd = end,
                  IsCompressed = isComp,
                  FilePath = relPath,
              };
              writtenChunks[key] = chunkRef;
            }

            if (!levelChunks.Any(c => c.Segment == chunkRef.Segment &&
                                      c.RomStart == chunkRef.RomStart &&
                                      c.RomEnd == chunkRef.RomEnd)) {
              levelChunks.Add(chunkRef);
            }
            levelChunkBySegment[seg] = chunkRef;
          });

      var memory = new Sm64Memory(recordingSource);
      var hardware = new N64Hardware<ISm64Memory> {
          Memory = memory,
          Rsp = new Rsp(),
      };
      hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };

      memory.TryLoadSegmentFromSource(
          0x15, constants.Segment15.OffsetInRom, seg15End, false, null);
      memory.TryLoadSegmentFromSource(
          0x02, constants.Segment2.OffsetInRom, seg02End, true, null);

      var level = new Level((ushort) levelId, 1, memory, presetTables, metadata);
      var recordedModels = new List<(byte modelId, uint addr, bool isGeoLayout, byte? areaId)>();

      ParseLevelForExtraction_(
          hardware,
          ref level,
          0x15,
          0,
          recordedModels);
      level.sortAndAddNoModelEntries();

      builderRoot.AddJsonFile(
          $"levels/{levelId}.json",
          new Sm64LevelManifest {
              LevelId = levelId,
              Name = Sm64LevelIds.NAME_BY_ID.GetValueOrDefault((ushort) levelId, levelId.ToString()),
              Region = rom.Region,
              SegmentChunks = levelChunks,
          });

      // Collect behavior metadata & animation tables per modelId in this level
      var animTablesByModelId = new Dictionary<byte, List<uint>>();
      var behaviorByModelId = new Dictionary<byte, uint>();
      foreach (var area in level.Areas) {
        foreach (var obj in area.Objects
                                .Concat(area.MacroObjects)
                                .Concat(area.SpecialObjects)) {
          if (!behaviorByModelId.ContainsKey(obj.ModelID) &&
              obj.getBehaviorAddress() != 0) {
            behaviorByModelId[obj.ModelID] = obj.getBehaviorAddress();
          }

          if (Sm64IdleAnimationReader.TryGetAnimationSource(
                  obj,
                  out var animTableAddr,
                  out _)) {
            if (!animTablesByModelId.TryGetValue(obj.ModelID, out var list)) {
              list = [];
              animTablesByModelId[obj.ModelID] = list;
            }
            if (!list.Contains(animTableAddr)) {
              list.Add(animTableAddr);
            }
          }
        }
      }

      foreach (var (modelId, addr, isGeoLayout, areaId) in recordedModels) {
        if (addr == 0) {
          continue;
        }

        var usedSegs = TraceModelSegments_(
            memory,
            addr,
            isGeoLayout,
            areaId,
            animTablesByModelId.GetValueOrDefault(modelId));
        var resolvedChunks = new List<Sm64SegmentChunkRef>();
        foreach (var usedSeg in usedSegs.OrderBy(s => s)) {
          if (levelChunkBySegment.TryGetValue(usedSeg, out var chunk)) {
            resolvedChunks.Add(chunk);
          }
        }

        if (resolvedChunks.Count == 0) {
          continue;
        }

        var animTables = animTablesByModelId.GetValueOrDefault(modelId) ?? [];
        var isMario = modelId == 0x01 && addr == MARIO_GEO_SEGMENTED_ADDRESS_;

        var segSignature = string.Join(
            "|",
            resolvedChunks.Select(c => $"{c.Segment:X2}:{c.FilePath}"));
        var animSignature = string.Join(",", animTables.Select(a => $"{a:X8}"));
        var dedupKey = $"{isGeoLayout}|{addr:X8}|{segSignature}|{animSignature}";
        if (!emittedModelKeys.Add(dedupKey)) {
          continue;
        }

        var behAddr = behaviorByModelId.GetValueOrDefault(modelId);
        var rawName = isMario
            ? "Mario"
            : metadata.TryFindObjectName(modelId, addr, behAddr) ??
              $"Model_0x{modelId:X2}_{addr:X8}";
        var sanitizedName = SanitizeFileName_(rawName);

        var isLevelExclusive = resolvedChunks.Any(c => c.Segment is 0x07 or 0x0E);
        var isGlobalOnly = resolvedChunks.All(c => GLOBAL_SEGMENTS_.Contains(c.Segment));

        string modelPath;
        if (isMario) {
          modelPath = "models/mario/model.json";
        } else if (isGlobalOnly) {
          var candidate = $"models/global/{sanitizedName}_{addr:X8}.json";
          if (!usedGlobalModelNames.Add(candidate)) {
            var hash = ComputeShortHash_(segSignature + animSignature);
            candidate = $"models/global/{sanitizedName}_{addr:X8}_{hash}.json";
          }
          modelPath = candidate;
        } else if (!isLevelExclusive) {
          var hash = ComputeShortHash_(segSignature + animSignature);
          modelPath = $"models/objects/{sanitizedName}_{addr:X8}_{hash}.json";
        } else {
          modelPath = $"models/levels/{levelId}/{sanitizedName}_{addr:X8}.json";
        }

        builderRoot.AddJsonFile(
            modelPath,
            new Sm64ModelManifest {
                Name = rawName,
                ModelId = modelId,
                GeoOrDlSegmentedAddress = addr,
                IsGeoLayout = isGeoLayout,
                UsesMarioAnimations = isMario,
                AnimTableSegmentedAddresses = [.. animTables],
                SegmentChunks = resolvedChunks,
            });
      }
    }

    ExtractMarioAnimations_(
        rom.Bytes,
        bundle.MarioAnimationsCsvFile,
        builderRoot);
  }

  private static void ExtractMarioAnimations_(
      byte[] romBytes,
      IReadOnlyTreeFile marioAnimationsCsvFile,
      ISimpleArchiveDirectory builderRoot) {
    if (MARIO_ANIM_DMA_TABLE_OFFSET_ + 4 > romBytes.Length) {
      return;
    }

    var nameByOffset = ParseMarioAnimationCsv_(marioAnimationsCsvFile);
    var count = BinaryPrimitives.ReadUInt32BigEndian(
        romBytes.AsSpan((int) MARIO_ANIM_DMA_TABLE_OFFSET_, 4));

    // DMA header at 0x4EC000 is { u32 count, u32 runtimeSrcAddr } followed by
    // (u32 relOffset, u32 size) entries starting at +0x08.
    for (var i = 0; i < count; ++i) {
      var entryOff = (int) MARIO_ANIM_DMA_TABLE_OFFSET_ + 8 + i * 8;
      if (entryOff + 8 > romBytes.Length) {
        break;
      }

      var relOffset = BinaryPrimitives.ReadUInt32BigEndian(
          romBytes.AsSpan(entryOff, 4));
      var size = BinaryPrimitives.ReadUInt32BigEndian(
          romBytes.AsSpan(entryOff + 4, 4));
      var absOffset = MARIO_ANIM_DMA_TABLE_OFFSET_ + relOffset;
      if (absOffset + size > romBytes.Length || size < 24) {
        continue;
      }

      var rawName = nameByOffset.TryGetValue(absOffset, out var csvName)
          ? csvName
          : $"anim_{i:D3}";
      var fileName = $"{i:D3}_{SanitizeFileName_(rawName)}.m64anim";
      var bytes = new byte[size];
      Array.Copy(romBytes, absOffset, bytes, 0, size);
      builderRoot.AddFile($"animations/mario/{fileName}", bytes);
    }
  }

  private static Dictionary<uint, string> ParseMarioAnimationCsv_(
      IReadOnlyTreeFile csvFile) {
    var map = new Dictionary<uint, string>();
    foreach (var rawLine in csvFile.ReadAllLines()) {
      var line = rawLine.Trim();
      if (line.Length == 0 || line.StartsWith('#')) {
        continue;
      }

      var commaIdx = line.IndexOf(',');
      if (commaIdx <= 0) {
        continue;
      }

      if (uint.TryParse(line.AsSpan(0, commaIdx).Trim(), out var offset)) {
        var name = line[(commaIdx + 1)..].Trim();
        if (name.Length > 0) {
          map[offset] = name;
        }
      }
    }
    return map;
  }

  private static void ParseLevelForExtraction_(
      IN64Hardware<ISm64Memory> sm64Hardware,
      ref Level lvl,
      byte seg,
      uint off,
      List<(byte modelId, uint addr, bool isGeoLayout, byte? areaId)> recordedModels) {
    // Capture CMD_21 / CMD_22 model definitions directly from the level dump via a second lightweight pass
    // or directly from LevelScripts.LevelScriptCommands_ForDump after LevelScripts.parse.
    LevelScripts.parse(sm64Hardware, ref lvl, seg, off);

    byte? currentAreaId = null;
    foreach (var cmdInfo in lvl.LevelScriptCommands_ForDump) {
      var data = cmdInfo.data;
      if (data.Length < 2) {
        continue;
      }

      switch (data[0]) {
        case 0x1F when data.Length >= 3:
          currentAreaId = data[2];
          break;
        case 0x20:
          currentAreaId = null;
          break;
        case 0x21 when data.Length >= 8:
          recordedModels.Add((
              data[3],
              BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4, 4)),
              false,
              currentAreaId));
          break;
        case 0x22 when data.Length >= 8:
          recordedModels.Add((
              data[3],
              BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4, 4)),
              true,
              currentAreaId));
          break;
      }
    }
  }

  private static HashSet<byte> TraceModelSegments_(
      Sm64Memory memory,
      uint addr,
      bool isGeoLayout,
      byte? areaId,
      List<uint>? animTableAddresses) {
    var tracer = new SegmentTracingSm64Memory(memory.WithAreaId(areaId));
    var geoSeg = (byte) (addr >> 24);
    tracer.RecordSegment(geoSeg);

    if (isGeoLayout) {
      var cmdList = new GeoScriptParser().TryParse(tracer, addr, areaId);
      if (cmdList != null) {
        TraceGeoCommandList_(tracer, cmdList);
      }
    } else {
      TraceDisplayList_(tracer, addr);
    }

    if (animTableAddresses != null) {
      foreach (var tableAddr in animTableAddresses) {
        TraceAnimTable_(tracer, tableAddr);
      }
    }

    return tracer.TouchedSegments;
  }

  private static void TraceGeoCommandList_(
      SegmentTracingSm64Memory tracer,
      IGeoCommandList cmdList) {
    foreach (var cmd in cmdList.Commands) {
      if (cmd is IGeoCommandWithBranch branch && branch.GeoCommandList != null) {
        TraceGeoCommandList_(tracer, branch.GeoCommandList);
      }

      if (cmd is IGeoCommandWithDisplayList withDl &&
          withDl.DisplayListSegmentedAddress is { } dlAddr &&
          dlAddr != 0) {
        TraceDisplayList_(tracer, dlAddr);
      }
    }
  }

  private static void TraceDisplayList_(
      SegmentTracingSm64Memory tracer,
      uint dlAddr) {
    tracer.RecordSegment((byte) (dlAddr >> 24));
    try {
      var dl = new F3dParser().Parse(tracer, dlAddr);
      var visited = new HashSet<IDisplayList>();
      TraceDisplayListOpcodes_(tracer, dl, visited);
    } catch {
      // Ignore malformed/unsupported DL opcodes when tracing dependencies.
    }
  }

  private static void TraceDisplayListOpcodes_(
      SegmentTracingSm64Memory tracer,
      IDisplayList dl,
      HashSet<IDisplayList> visited) {
    if (!visited.Add(dl)) {
      return;
    }

    foreach (var op in dl.OpcodeCommands) {
      switch (op) {
        case DlOpcodeCommand dlOp:
          tracer.RecordSegment((byte) (dlOp.SegmentedAddress >> 24));
          foreach (var branch in dlOp.PossibleBranches) {
            TraceDisplayListOpcodes_(tracer, branch, visited);
          }
          break;
        case SetTimgOpcodeCommand timgOp:
          tracer.RecordSegment((byte) (timgOp.TextureSegmentedAddress >> 24));
          break;
      }
    }
  }

  private static void TraceAnimTable_(
      SegmentTracingSm64Memory tracer,
      uint animTableAddr) {
    var tableSeg = (byte) (animTableAddr >> 24);
    tracer.RecordSegment(tableSeg);

    var segBytes = tracer.TryGetSegmentData(tableSeg, tracer.AreaId);
    if (segBytes == null) {
      return;
    }

    var startOff = (int) (animTableAddr & 0x00FFFFFF);
    var firstAnimOff = int.MaxValue;
    for (var pos = startOff;
         pos + 4 <= segBytes.Length && pos < firstAnimOff && (pos - startOff) < 512;
         pos += 4) {
      var ptr = BinaryPrimitives.ReadUInt32BigEndian(segBytes.AsSpan(pos, 4));
      if (ptr == 0 || (ptr >> 24) != tableSeg) {
        break;
      }

      var animOff = (int) (ptr & 0x00FFFFFF);
      if (animOff + 24 > segBytes.Length) {
        break;
      }

      firstAnimOff = Math.Min(firstAnimOff, animOff);
      var valuesAddr = BinaryPrimitives.ReadUInt32BigEndian(
          segBytes.AsSpan(animOff + 12, 4));
      var indexAddr = BinaryPrimitives.ReadUInt32BigEndian(
          segBytes.AsSpan(animOff + 16, 4));
      if (valuesAddr != 0) tracer.RecordSegment((byte) (valuesAddr >> 24));
      if (indexAddr != 0) tracer.RecordSegment((byte) (indexAddr >> 24));
    }
  }

  private static string SanitizeFileName_(string name) {
    var sb = new StringBuilder(name.Length);
    var invalid = Path.GetInvalidFileNameChars();
    foreach (var ch in name) {
      if (ch == '/' || ch == '\\' || invalid.Contains(ch)) {
        sb.Append('_');
      } else {
        sb.Append(ch);
      }
    }
    var trimmed = sb.ToString().Trim().TrimEnd('.');
    return trimmed.Length > 0 ? trimmed : "unnamed";
  }

  private static string ComputeShortHash_(string input) {
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
    return Convert.ToHexString(bytes.AsSpan(0, 4)).ToLowerInvariant();
  }

  private sealed class RecordingSegmentSource(
      ISm64SegmentSource inner,
      Action<byte, uint, uint, bool, byte[]> onLoaded)
      : ISm64SegmentSource {
    public bool TryLoadSegment(
        byte segment,
        uint romStart,
        uint romEnd,
        bool isCompressed,
        out Sm64SegmentData segmentData) {
      if (!inner.TryLoadSegment(
              segment,
              romStart,
              romEnd,
              isCompressed,
              out segmentData)) {
        return false;
      }

      onLoaded(segment, romStart, romEnd, isCompressed, segmentData.Data);
      return true;
    }
  }

  private sealed class SegmentTracingSm64Memory(IReadOnlySm64Memory inner)
      : IReadOnlySm64Memory {
    public HashSet<byte> TouchedSegments { get; } = [];
    public byte? AreaId => inner.AreaId;
    public Endianness Endianness => inner.Endianness;

    public void RecordSegment(byte seg) {
      if (seg != 0) {
        this.TouchedSegments.Add(seg);
      }
    }

    public byte[]? TryGetSegmentData(ushort segment, byte? areaId = null) {
      this.RecordSegment((byte) segment);
      return inner.TryGetSegmentData(segment, areaId);
    }

    public bool IsSegmentMio0(byte segment, byte? areaId = null)
      => inner.IsSegmentMio0(segment, areaId);

    public uint DecodeSegmentAddressSafe(byte segment, uint offset, byte? areaId = null)
      => inner.DecodeSegmentAddressSafe(segment, offset, areaId);

    public uint DecodeSegmentAddress(uint segOffset, byte? areaId = null)
      => inner.DecodeSegmentAddress(segOffset, areaId);

    public bool IsValidSegment(uint segmentIndex) {
      this.RecordSegment((byte) segmentIndex);
      return inner.IsValidSegment(segmentIndex);
    }

    public bool IsValidSegmentedAddress(uint segmentedAddress) {
      this.RecordSegment((byte) (segmentedAddress >> 24));
      return inner.IsValidSegmentedAddress(segmentedAddress);
    }

    public SchemaBinaryReader OpenAtSegmentedAddress(uint segmentedAddress) {
      this.RecordSegment((byte) (segmentedAddress >> 24));
      return inner.OpenAtSegmentedAddress(segmentedAddress);
    }

    public bool TryOpenReaderAt(uint segmentedAddress, out IBinaryReader? reader) {
      this.RecordSegment((byte) (segmentedAddress >> 24));
      return inner.TryOpenReaderAt(segmentedAddress, out reader);
    }

    public IEnumerable<SchemaBinaryReader> OpenPossibilitiesAtSegmentedAddress(
        uint address) {
      this.RecordSegment((byte) (address >> 24));
      return inner.OpenPossibilitiesAtSegmentedAddress(address);
    }

    public bool TryToOpenPossibilitiesAtSegmentedAddress(
        uint segmentedAddress,
        out IEnumerable<SchemaBinaryReader> possibilities) {
      this.RecordSegment((byte) (segmentedAddress >> 24));
      return inner.TryToOpenPossibilitiesAtSegmentedAddress(
          segmentedAddress,
          out possibilities);
    }

    public SchemaBinaryReader OpenSegment(ISegmentChunk segmentChunk, uint? offset = null)
      => inner.OpenSegment(segmentChunk, offset);

    public IEnumerable<SchemaBinaryReader> OpenPossibilitiesForSegment(uint segmentIndex) {
      this.RecordSegment((byte) segmentIndex);
      return inner.OpenPossibilitiesForSegment(segmentIndex);
    }

    public SchemaBinaryReader OpenSegment(uint segmentIndex) {
      this.RecordSegment((byte) segmentIndex);
      return inner.OpenSegment(segmentIndex);
    }

    public bool IsSegmentCompressed(uint segmentIndex)
      => inner.IsSegmentCompressed(segmentIndex);

    public ISegmentChunk GetSegment(uint segmentAddress)
      => inner.GetSegment(segmentAddress);
  }
}
