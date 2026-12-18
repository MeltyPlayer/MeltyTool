using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;

using f3dzex2.io;

using fin.io;
using fin.schema;

using schema.binary;

namespace UoT.memory {
  public sealed class ZSegments {
    public static ZSegments Instance { get; private set; }

    public IReadOnlyList<ZObject> Objects { get; }
    public IReadOnlyList<ZCodeFiles> ActorCode { get; }
    public IReadOnlyList<ZScene> Scenes { get; }
    public IReadOnlyList<ZOtherData> Others { get; }

    private ZSegments(
        IList<ZObject> objects,
        IList<ZCodeFiles> actorCode,
        IList<ZScene> levels,
        IList<ZOtherData> others) {
      this.Objects = new ReadOnlyCollection<ZObject>(objects);
      this.ActorCode = new ReadOnlyCollection<ZCodeFiles>(actorCode);
      this.Scenes = new ReadOnlyCollection<ZScene>(levels);
      this.Others = new ReadOnlyCollection<ZOtherData>(others);
    }

    public static ZSegments InitializeFromFile(IStandaloneFile romFile) {
      using var stream = romFile.OpenRead();
      var romIdOffset = FindAlignedZeldaHeaderOffset_(stream);
      if (romIdOffset < 0) {
        throw new NotSupportedException();
      }

      using var br =
          new SchemaBinaryReader(stream, Endianness.BigEndian);
      var i = romIdOffset + 0xd;

      br.Position = i;
      while ((br.ReadByte() >> 4) != 3) {
        ;
      }

      i = (br.Position -= 1);

      var buildDate = br.ScopedReadAt(i, () => br.ReadString(17));
      var segmentOffset = (int) (i + 0x20);

      int nameOffset;

      switch (buildDate) {
        case "00-07-31 17:04:16": {
          nameOffset = -1;
          break;
        }
        case "03-02-21 00:16:31" or "03-02-21 00:49:18": {
          nameOffset = 0xBE80;
          break;
        }
        default: throw new NotSupportedException();
      }

      return InitializeFromSchemaBinaryReader(br, segmentOffset, nameOffset);
    }

    private static long FindAlignedZeldaHeaderOffset_(Stream stream) {
      const int chunkSize = 64 * 1024;
      var buffer = ArrayPool<byte>.Shared.Rent(chunkSize);
      try {
        long chunkBaseOffset = 0;
        int bytesRead;
        while ((bytesRead = stream.ReadAtLeast(
                    buffer.AsSpan(0, chunkSize),
                    chunkSize,
                    throwOnEndOfStream: false)) > 0) {
          var span = buffer.AsSpan(0, bytesRead);
          var searchPos = 0;
          while (searchPos <= span.Length - 6) {
            var relIdx = span[searchPos..].IndexOf("zelda@"u8);
            if (relIdx < 0) {
              break;
            }

            var matchPos = searchPos + relIdx;
            if ((matchPos & 15) == 0) {
              return chunkBaseOffset + matchPos;
            }

            searchPos = matchPos + 1;
          }

          chunkBaseOffset += bytesRead;
        }

        return -1;
      } finally {
        ArrayPool<byte>.Shared.Return(buffer);
      }
    }

    public static ZSegments InitializeFromSchemaBinaryReader(
        SchemaBinaryReader br,
        int segmentOffset,
        int nameOffset) {
      var zSegments = GetZSegments_(br, segmentOffset, nameOffset);

      var objects = new List<ZObject>();
      var actorCode = new List<ZCodeFiles>();
      var scenes = new LinkedList<ZScene>();
      var others = new List<ZOtherData>();

      foreach (var zSegment in zSegments) {
        var fileName = zSegment.FileName;
        var segment = zSegment.SegmentChunk;

        BZFile file;
        if (fileName.StartsWith("object_")) {
          var obj = new ZObject(segment);
          file = obj;

          objects.Add(obj);
        } else if (fileName.StartsWith("ovl_")) {
          var ovl = new ZCodeFiles(segment);
          file = ovl;

          actorCode.Add(ovl);
        } else if (fileName.EndsWith("_scene")) {
          var scene = new ZScene(segment);
          file = scene;

          scenes.AddLast(scene);
        } else if (fileName.Contains("_room")) {
          var scene = scenes.Last.Value;

          var map = new ZMap(segment) { Scene = scene };
          file = map;

          var mapCount = scene.Maps?.Length ?? 0;
          Array.Resize(ref scene.Maps, mapCount + 1);
          scene.Maps[mapCount] = map;
        } else {
          var other = new ZOtherData(segment);
          file = other;

          others.Add(other);
        }

        file.FileName = fileName;
      }

      return Instance = new ZSegments(objects, actorCode, scenes.ToArray(), others);
    }

    [Unknown]
    private static IEnumerable<ZSegment> GetZSegments_(
        SchemaBinaryReader br,
        int segmentOffset,
        long nameOffset) {
      var segments = new LinkedList<ZSegment>();

      br.ScopedReadAt(
          segmentOffset,
          () => {
            while (true) {
              var startAddress = br.ReadUInt32();
              var endAddress = br.ReadUInt32();

              if (startAddress == 0 && endAddress == 0) {
                break;
              }

              var unk0 = br.ReadUInt32();
              var unk1 = br.ReadUInt32();

              var fileNameBuilder = new StringBuilder();
              var pos = br.Position;
              br.Position = nameOffset;
              var inName = false;
              while (true) {
                var c = br.ReadChar();

                if (c == '\0') {
                  if (inName) {
                    break;
                  }
                } else {
                  inName = true;
                  fileNameBuilder.Append(c);
                }
              }
              nameOffset = br.Position;
              br.Position = pos;

              var fileName = fileNameBuilder.ToString();

              segments.AddLast(new ZSegment {
                  FileName = fileName,
                  SegmentChunk = new SliceSegmentChunk {
                      OffsetInRom = startAddress,
                      Length = endAddress - startAddress,
                  }
              });
            }
          });

      return segments;
    }

    private class ZSegment {
      public required string FileName { get; init; }
      public required ISegmentChunk SegmentChunk { get; init; }
    }
  }
}