using System.Numerics;

using CommunityToolkit.Diagnostics;

using fin.data.dictionaries;
using fin.io;
using fin.math.rotations;
using fin.schema;
using fin.util.asserts;

using level5.decompression;

using schema.binary;
using schema.binary.attributes;


namespace level5.schema;

/// <summary>
///   Skeletal and mesh-visibility animation (<c>.mtn2</c> / <c>MTN2</c>).
/// </summary>
public sealed partial class Mtn2 {
  public GenericAnimation Anim { get; } = new GenericAnimation();

  public ListDictionary<uint, (short, short)> Somethings { get; } = new();

  [BinarySchema]
  public sealed partial class AnimTrack : IBinaryDeserializable {
    public byte Type { get; set; }
    public byte DataType { get; set; }

    /// <summary>
    ///   Optional 3-bit override for bits 13..15 (0xE000) of each track
    ///   keyframe-header ushort (ELF 0x001ca70c..0x001ca830; 0 preserves
    ///   per-bone header mode bits).
    /// </summary>
    public byte InterpolationModeOverride { get; set; }

    public byte DataCount { get; set; }
    public ushort Start { get; set; }
    public ushort End { get; set; }
  }

  public void Open(IReadOnlyStandaloneFile mtn2File) {
    var endianness = Endianness.LittleEndian;
    using var r = mtn2File.OpenReadAsBinary(endianness);
    var fileHeader = r.ReadNew<Mtn2FileHeader_>();
    var positionCount = fileHeader.PositionCount;
    var rotationCount = fileHeader.RotationCount;
    var scaleCount = fileHeader.ScaleCount;
    var toggledPrmCount = fileHeader.ToggledPrmCount;
    var boneCount = fileHeader.BoneCount;

    this.Anim.FrameCount = fileHeader.FrameCount;
    this.Anim.NameHash = fileHeader.NameInfo.NameHash;
    this.Anim.Name = fileHeader.NameInfo.Name;

    var data = new Level5Decompressor().Decompress(fileHeader.CompressedData);

    using (var d =
           new SchemaBinaryReader(new MemoryStream(data), endianness)) {
      var dataHeader = d.ReadNew<Mtn2DataHeader_>();
      var trackInfoOffset = dataHeader.TrackInfoOffset;
      var dataOffset = dataHeader.DataOffset;

      var hashes = dataHeader.Hashes;
      Asserts.Equal(toggledPrmCount + boneCount, hashes.Length);

      var tracks = dataHeader.Tracks;

      // Data

      foreach (var v in hashes) {
        var node = new GenericAnimationTransform();
        node.Hash = v;
        node.HashType = AnimNodeHashType.CRC32C;
        this.Anim.TransformNodes.Add(node);
      }

      var offset = 0;
      this.ReadFrameData_(d,
                          offset,
                          positionCount,
                          dataOffset,
                          boneCount,
                          tracks[0],
                          hashes);
      offset += positionCount;
      this.ReadFrameData_(d,
                          offset,
                          rotationCount,
                          dataOffset,
                          boneCount,
                          tracks[1],
                          hashes);
      offset += rotationCount;
      this.ReadFrameData_(d,
                          offset,
                          scaleCount,
                          dataOffset,
                          boneCount,
                          tracks[2],
                          hashes);
      offset += scaleCount;
      this.ReadFrameData_(d,
                          offset,
                          toggledPrmCount,
                          dataOffset,
                          boneCount,
                          tracks[3],
                          hashes);
    }
  }

  [BinarySchema]
  private sealed partial class Mtn2FileHeader_ : IBinaryDeserializable {
    [SkipToPosition(0x08)]
    public int DecomSize { get; private set; }

    private uint nameOffset_;
    private uint compDataOffset_;
    public int PositionCount { get; private set; }
    public int RotationCount { get; private set; }
    public int ScaleCount { get; private set; }

    // This corresponds to PRMs that may be toggled on/off in the animation.
    public int ToggledPrmCount { get; private set; }

    // This corresponds to bones that will be moved in the animation.
    public int BoneCount { get; private set; }

    [SkipToPosition(0x54)]
    public int FrameCount { get; private set; }

    [RAtPointer(nameof(nameOffset_))]
    public Mtn2NameInfo_ NameInfo { get; } = new();

    [RAtPointer(nameof(compDataOffset_))]
    [RUntilEof]
    public byte[] CompressedData { get; private set; } = [];
  }

  [BinarySchema]
  private sealed partial class Mtn2NameInfo_ : IBinaryDeserializable {
    public uint NameHash { get; private set; }

    [StringEncoding(TextEncoding.ShiftJis)]
    [NullTerminated]
    public string Name { get; private set; }
  }

  [BinarySchema]
  private sealed partial class Mtn2DataHeader_ : IBinaryDeserializable {
    private uint hashTableOffset_;
    public uint TrackInfoOffset { get; private set; }
    public uint DataOffset { get; private set; }

    [Ignore]
    private int HashCount_
      => (int) ((this.TrackInfoOffset - this.hashTableOffset_) / sizeof(uint));

    [RAtPointer(nameof(hashTableOffset_))]
    [RElementCount(nameof(HashCount_))]
    public uint[] Hashes { get; private set; }

    [RAtPointer(nameof(TrackInfoOffset))]
    [ElementCount(4)]
    [RPointersToElements(IntegerType.UInt16)]
    public AnimTrack[] Tracks { get; private set; }
  }

  private void ReadFrameData_(IBinaryReader br,
                              int offset,
                              int count,
                              uint dataOffset,
                              int boneCount,
                              AnimTrack track,
                              IReadOnlyList<uint> hashes) {
    for (int i = offset; i < offset + count; i++) {
      br.Position = ((uint) (dataOffset + 4 * 4 * i));
      var flagOffset = br.ReadUInt32();
      var keyFrameOffset = br.ReadUInt32();
      var keyDataOffset = br.ReadUInt32();
      br.AssertUInt32(0);

      br.Position = (flagOffset);
      var boneIndex = br.ReadInt16();
      var keyFrameCount = br.ReadByte();
      var flag = br.ReadByte();

      var nodeIndex = boneIndex + (flag == 0 ? boneCount : 0);

      var node = this.Anim.TransformNodes[nodeIndex];

      br.Position = (keyDataOffset);
      for (int k = 0; k < keyFrameCount; k++) {
        var temp = br.Position;
        br.Position = ((uint) (keyFrameOffset + k * 2));
        var frame = br.ReadInt16();
        br.Position = (temp);

        if (br.Eof) {
          break;
        }

        float[] animdata = new float[track.DataCount];
        ulong boneVisibilityData = 0;
        for (int j = 0; j < track.DataCount; j++)
          switch (track.DataType) {
            case 1:
              animdata[j] = br.ReadInt16() / (float) short.MaxValue;
              break;
            case 2:
              animdata[j] = br.ReadSingle();
              break;
            case 4:
              switch (flag) {
                case 0: {
                  animdata[j] = br.ReadByte();
                  break;
                }
                case 0x20: {
                  boneVisibilityData = br.ReadUInt64();
                  break;
                }
                default: {
                  throw new NotImplementedException(
                      $"Flag with value: {flag.ToHexString()}");
                }
              }
              break;
            default:
              throw new NotImplementedException(
                  "Data Type " + track.DataType + " not implemented");
          }

        switch (track.Type) {
          case 1:
            node.AddKey(frame,
                        animdata[0],
                        AnimationTrackFormat.TranslateX);
            node.AddKey(frame,
                        animdata[1],
                        AnimationTrackFormat.TranslateY);
            node.AddKey(frame,
                        animdata[2],
                        AnimationTrackFormat.TranslateZ);
            break;
          case 2:
            // TODO: Invert?
            var e = QuaternionUtil.ToEulerRadians(
                new Quaternion(animdata[0],
                               animdata[1],
                               animdata[2],
                               animdata[3]));
            node.AddKey(frame, e.X, AnimationTrackFormat.RotateX);
            node.AddKey(frame, e.Y, AnimationTrackFormat.RotateY);
            node.AddKey(frame, e.Z, AnimationTrackFormat.RotateZ);
            break;
          case 3:
            node.AddKey(frame, animdata[0], AnimationTrackFormat.ScaleX);
            node.AddKey(frame, animdata[1], AnimationTrackFormat.ScaleY);
            node.AddKey(frame, animdata[2], AnimationTrackFormat.ScaleZ);
            break;
          case 9: {
            switch (flag) {
              case 0x00: {
                this.Somethings.Add(node.Hash,
                                    (frame, (short) Math.Round(animdata[0])));
                break;
              }
              case 0x20: {
                // Packed 64-bit PRM visibility bitmask; PRM hashes follow boneCount bone hashes
                // (compare nodeIndex = boneIndex + (flag == 0 ? boneCount : 0) above).
                var maxBits = Math.Min(64, hashes.Count - (boneCount + boneIndex));
                for (var b = 0; b < maxBits; ++b) {
                  var isActive = (boneVisibilityData >> b) & 1;
                  this.Somethings.Add(hashes[boneCount + boneIndex + b],
                                      (frame, (short) isActive));
                }
                break;
              }
            }
            break;
          }
          default:
            throw new NotImplementedException(
                "Track Type " + track.Type + " not implemented");
        }
      }
    }
  }
}