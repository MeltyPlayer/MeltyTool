using f3dzex2.io;

using fin.util.asserts;
using fin.util.enumerables;

using schema.binary;

using sm64.schema;

namespace sm64.memory {
  public sealed record Sm64SegmentData(
      byte[] Data,
      uint SegStart = 0,
      bool IsMio0 = false);

  public interface ISm64SegmentSource {
    bool TryLoadSegment(byte segment,
                        uint romStart,
                        uint romEnd,
                        bool isCompressed,
                        out Sm64SegmentData segmentData);
  }

  public interface IReadOnlySm64Memory : IReadOnlyN64Memory {
    byte? AreaId { get; }

    byte[]? TryGetSegmentData(ushort segment, byte? areaId = null) => null;

    bool IsSegmentMio0(byte segment, byte? areaId = null) => false;

    uint DecodeSegmentAddressSafe(byte segment, uint offset, byte? areaId = null)
      => 0xFFFFFFFF;

    uint DecodeSegmentAddress(uint segOffset, byte? areaId = null)
      => 0xFFFFFFFF;
  }

  public interface ISm64Memory : IN64Memory, IReadOnlySm64Memory {
    new byte? AreaId { get; set; }

    void ClearSegments(bool preserveGlobalBanks = true) {}

    void SetSegmentData(
        byte segment,
        byte[] data,
        byte? areaId = null,
        uint segStart = 0,
        bool isMio0 = false) {}

    bool TryLoadSegmentFromSource(
        byte segment,
        uint romStart,
        uint romEnd,
        bool isCompressed,
        byte? areaId = null) => false;
  }

  public sealed class Sm64Memory(ISm64SegmentSource? segmentSource = null)
      : ISm64Memory {
    private readonly Dictionary<byte, Sm64SegmentData> segments_ = new();
    private readonly Dictionary<(byte areaId, byte segment), Sm64SegmentData>
        areaSegments_ = new();

    public Sm64Memory WithAreaId(byte? areaId) {
      var clone = new Sm64Memory(segmentSource) { AreaId = areaId };
      foreach (var (seg, bank) in this.segments_) {
        clone.segments_[seg] = bank;
      }
      foreach (var (key, bank) in this.areaSegments_) {
        clone.areaSegments_[key] = bank;
      }
      return clone;
    }

    public byte? AreaId { get; set; }

    public Endianness Endianness => Endianness.BigEndian;

    public void ClearSegments(bool preserveGlobalBanks = true) {
      if (preserveGlobalBanks) {
        foreach (var key in this.segments_.Keys.ToArray()) {
          if (key is 0x15 or 0x02) {
            continue;
          }
          this.segments_.Remove(key);
        }
      } else {
        this.segments_.Clear();
      }

      this.areaSegments_.Clear();
    }

    public void SetSegmentData(
        byte segment,
        byte[] data,
        byte? areaId = null,
        uint segStart = 0,
        bool isMio0 = false) {
      var segData = new Sm64SegmentData(data, segStart, isMio0);
      if (areaId != null) {
        this.areaSegments_[(areaId.Value, segment)] = segData;
      } else {
        this.segments_[segment] = segData;
      }
    }

    public bool TryLoadSegmentFromSource(
        byte segment,
        uint romStart,
        uint romEnd,
        bool isCompressed,
        byte? areaId = null) {
      if (segmentSource == null ||
          !segmentSource.TryLoadSegment(
              segment,
              romStart,
              romEnd,
              isCompressed,
              out var segData)) {
        return false;
      }

      this.SetSegmentData(
          segment,
          segData.Data,
          areaId,
          segData.SegStart,
          segData.IsMio0);
      return true;
    }

    private Sm64SegmentData? TryGetSegmentBank_(ushort segment, byte? areaId) {
      var segByte = (byte) segment;
      if (areaId != null &&
          this.areaSegments_.TryGetValue((areaId.Value, segByte),
                                         out var areaBank)) {
        return areaBank;
      }

      if (this.segments_.TryGetValue(segByte, out var bank)) {
        return bank;
      }

      return null;
    }

    public byte[]? TryGetSegmentData(ushort segment, byte? areaId = null) {
      var bank = this.TryGetSegmentBank_(segment, areaId);
      if (bank != null) {
        return bank.Data;
      }

      if (this.segments_.Count == 0 && this.areaSegments_.Count == 0 && segmentSource == null) {
        return ROM.Instance.getSegment(segment, areaId);
      }

      return null;
    }

    public bool IsSegmentMio0(byte segment, byte? areaId = null) {
      var bank = this.TryGetSegmentBank_(segment, areaId);
      if (bank != null) {
        return bank.IsMio0;
      }

      if (this.segments_.Count == 0 && this.areaSegments_.Count == 0 && segmentSource == null) {
        return ROM.Instance.isSegmentMIO0(segment, areaId);
      }

      return false;
    }

    public uint DecodeSegmentAddressSafe(byte segment, uint offset, byte? areaId = null) {
      var bank = this.TryGetSegmentBank_(segment, areaId);
      if (bank != null) {
        return bank.IsMio0 ? 0xFFFFFFFF : bank.SegStart + offset;
      }

      if (this.segments_.Count == 0 && this.areaSegments_.Count == 0 && segmentSource == null) {
        return ROM.Instance.decodeSegmentAddress_safe(segment, offset, areaId);
      }

      return 0xFFFFFFFF;
    }

    public uint DecodeSegmentAddress(uint segOffset, byte? areaId = null) {
      var seg = (byte) (segOffset >> 24);
      var off = segOffset & 0x00FFFFFF;
      var bank = this.TryGetSegmentBank_(seg, areaId);
      if (bank != null) {
        if (bank.IsMio0) {
          return 0xFFFFFFFF;
        }
        return bank.SegStart + off;
      }

      if (this.segments_.Count == 0 && this.areaSegments_.Count == 0 && segmentSource == null) {
        return ROM.Instance.decodeSegmentAddress(segOffset, areaId);
      }

      return 0xFFFFFFFF;
    }

    public IEnumerable<SchemaBinaryReader> OpenPossibilitiesAtSegmentedAddress(
        uint address)
      => this.OpenAtSegmentedAddress(address).Yield();

    public bool TryToOpenPossibilitiesAtSegmentedAddress(
        uint segmentedAddress,
        out IEnumerable<SchemaBinaryReader> possibilities) {
      if (this.TryOpenSegmentBytes_(segmentedAddress, out var data, out var offset)) {
        var br = new SchemaBinaryReader(data, SchemaConstants.SM64_ENDIANNESS);
        br.Position = offset;
        possibilities = br.Yield();
        return true;
      }

      possibilities = [];
      return false;
    }

    public SchemaBinaryReader OpenSegment(ISegmentChunk segmentChunk, uint? offset = null) {
      throw new NotImplementedException();
    }

    public IEnumerable<SchemaBinaryReader> OpenPossibilitiesForSegment(
        uint segmentIndex) {
      throw new NotImplementedException();
    }

    public bool IsValidSegment(uint segmentIndex)
      => this.TryGetSegmentData((ushort) segmentIndex, this.AreaId) != null;

    public bool IsValidSegmentedAddress(uint segmentedAddress)
      => this.TryOpenSegmentBytes_(segmentedAddress, out _, out _);

    public SchemaBinaryReader OpenAtSegmentedAddress(uint segmentedAddress) {
      IoUtils.SplitSegmentedAddress(segmentedAddress,
                                    out var segment,
                                    out var offset);
      var br = new SchemaBinaryReader(
          Asserts.CastNonnull(this.TryGetSegmentData(segment, this.AreaId)),
          SchemaConstants.SM64_ENDIANNESS);
      br.Position = offset;
      return br;
    }

    public bool TryOpenReaderAt(uint segmentedAddress, out IBinaryReader? reader) {
      if (this.TryOpenSegmentBytes_(segmentedAddress, out var data, out var offset)) {
        var br = new SchemaBinaryReader(data, SchemaConstants.SM64_ENDIANNESS);
        br.Position = offset;
        reader = br;
        return true;
      }

      reader = null;
      return false;
    }

    private bool TryOpenSegmentBytes_(
        uint segmentedAddress,
        out byte[] data,
        out uint offset) {
      IoUtils.SplitSegmentedAddress(segmentedAddress,
                                    out var segment,
                                    out offset);
      var segBytes = this.TryGetSegmentData(segment, this.AreaId);
      if (segBytes == null || offset >= segBytes.Length) {
        data = [];
        return false;
      }

      data = segBytes;
      return true;
    }

    public SchemaBinaryReader OpenSegment(uint segmentIndex) {
      throw new NotImplementedException();
    }

    public bool IsSegmentCompressed(uint segmentIndex)
      => this.IsSegmentMio0((byte) segmentIndex, this.AreaId);

    public ISegmentChunk GetSegment(uint segmentAddress)
      => new SliceSegmentChunk { OffsetInRom = 0, Length = 0 };

    public void AddSegment(uint segmentIndex, ISegmentChunk segmentChunk) {
      throw new NotImplementedException();
    }

    public void SetSegment(uint segmentIndex, ISegmentChunk segmentChunk) {
      throw new NotImplementedException();
    }
  }
}
