using f3dzex2.io;

using LIBMIO0;

using sm64.memory;
using sm64.src;

namespace sm64 {
  public enum ROM_Region {
    JAPAN,
    JAPAN_SHINDOU,
    NORTH_AMERICA,
    EUROPE,
    CHINESE_IQUE
  };

  public enum ROM_Type {
    VANILLA, // 8MB Compressed ROM
    EXTENDED // Uncompressed ROM
  };

  public enum ROM_Endian {
    BIG, // .z64
    LITTLE, // .n64
    MIXED // .v64
  };

  public sealed class ROM {
    private static ROM? instance; // Singleton

    public static ROM Instance => instance ??= new ROM();

    public string Filepath { get; set; } = "";

    private byte[] writeMask;

    //private uint[] segStart = new uint[0x20];
    //private bool[] segIsMIO0 = new bool[0x20];
    //private byte[][] segData = new byte[0x20][];
    private Dictionary<byte, SegBank> segData = new Dictionary<byte, SegBank>();

    private Dictionary<byte, Dictionary<byte, SegBank>> areaSegData = new();

    public uint Seg02_uncompressedOffset { get; private set; } = 0;

    public bool Seg02_isFakeMIO0 { get; private set; } = false;

    public ROM_Region Region { get; private set; } = ROM_Region.NORTH_AMERICA;

    public ROM_Endian Endian { get; private set; } = ROM_Endian.BIG;

    public ROM_Type Type { get; private set; } = ROM_Type.VANILLA;

    public MemoryConstants LocalMemoryConstants { get; private set; }

    public byte[] Bytes { get; private set; }

    private void checkROM() {
      if (this.Bytes[0] == 0x80 && this.Bytes[1] == 0x37)
        this.Endian = ROM_Endian.BIG;
      else if (this.Bytes[0] == 0x37 && this.Bytes[1] == 0x80)
        this.Endian = ROM_Endian.MIXED;
      else if (this.Bytes[0] == 0x40 && this.Bytes[1] == 0x12)
        this.Endian = ROM_Endian.LITTLE;

      if (this.Endian == ROM_Endian.MIXED)
        this.swapMixedBig();
      else if (this.Endian == ROM_Endian.LITTLE)
        this.swapLittleBig();

      if (this.Bytes[0x3E] == 0x45)
        this.Region = ROM_Region.NORTH_AMERICA;
      else if (this.Bytes[0x3E] == 0x50)
        this.Region = ROM_Region.EUROPE;
      else if (this.Bytes[0x3E] == 0x4A) {
        if (this.Bytes[0x3F] < 3)
          this.Region = ROM_Region.JAPAN;
        else
          this.Region = ROM_Region.JAPAN_SHINDOU;
      } else if (this.Bytes[0x3E] == 0x00) {
        this.Region = ROM_Region.CHINESE_IQUE;
      }

      this.LocalMemoryConstants = this.GetMemoryConstantsForRegion_(this.Region);
      Globals.MemoryConstants = this.LocalMemoryConstants;

      this.findAndSetSegment02();

      if (this.Bytes[this.LocalMemoryConstants.Segment15.OffsetInRom] == 0x17)
        this.Type = ROM_Type.EXTENDED;
      else
        this.Type = ROM_Type.VANILLA;
    }

    private MemoryConstants GetMemoryConstantsForRegion_(ROM_Region region) {
      switch (region) {
        case ROM_Region.NORTH_AMERICA: {
          var segment15Start = this.readWordUnsigned(0x2A622C);
          var segment15End = this.readWordUnsigned(0x2A6230);
          return MemoryConstants.NA_CONSTANTS with {
              Segment15 = new SliceSegmentChunk {
                  OffsetInRom = segment15Start,
                  Length = segment15End - segment15Start,
              }
          };
        }
        default:
          throw new NotImplementedException();
      }
    }

    private void swapMixedBig() {
      for (int i = 0; i < this.Bytes.Length; i += 2) {
        byte temp = this.Bytes[i];
        this.Bytes[i] = this.Bytes[i + 1];
        this.Bytes[i + 1] = temp;

        temp = this.writeMask[i];
        this.writeMask[i] = this.writeMask[i + 1];
        this.writeMask[i + 1] = temp;
      }
    }

    private void swapLittleBig() {
      byte[] temp = new byte[4];
      for (int i = 0; i < this.Bytes.Length; i += 4) {
        temp[0] = this.Bytes[i + 0];
        temp[1] = this.Bytes[i + 1];
        temp[2] = this.Bytes[i + 2];
        temp[3] = this.Bytes[i + 3];
        this.Bytes[i + 0] = temp[3];
        this.Bytes[i + 1] = temp[2];
        this.Bytes[i + 2] = temp[1];
        this.Bytes[i + 3] = temp[0];

        temp[0] = this.writeMask[i + 0];
        temp[1] = this.writeMask[i + 1];
        temp[2] = this.writeMask[i + 2];
        temp[3] = this.writeMask[i + 3];
        this.writeMask[i + 0] = temp[3];
        this.writeMask[i + 1] = temp[2];
        this.writeMask[i + 2] = temp[1];
        this.writeMask[i + 3] = temp[0];
      }
    }

    public void clearSegments() {
      foreach (KeyValuePair<byte, SegBank> kvp in this.segData.ToArray()) {
        if ((new[] {0x15, 2}).Contains(kvp.Key))
          continue;
        this.segData.Remove(kvp.Key);
      }

      this.areaSegData.Clear();
    }

    public void readFile(string filename) {
      this.Filepath = filename;
      this.readFromBytes(File.ReadAllBytes(filename));
    }

    public void readFromBytes(byte[] bytes) {
      this.Bytes = bytes;
      this.writeMask = new byte[this.Bytes.Length];
      this.checkROM();
    }

    public void setSegment(uint index,
                           uint segmentStart,
                           uint segmentEnd,
                           bool isMIO0,
                           byte? areaID) {
      this.setSegment(index, segmentStart, segmentEnd, isMIO0, false, 0, areaID);
    }

    public void setSegment(uint index,
                           uint segmentStart,
                           uint segmentEnd,
                           bool isMIO0,
                           bool fakeMIO0,
                           uint uncompressedOffset,
                           byte? areaID) {
      if (segmentStart > segmentEnd)
        return;

      SegBank seg = new SegBank();
      seg.SegID = (byte) index;

      if (!isMIO0) {
        seg.SegStart = segmentStart;
        seg.IsMIO0 = false;
        uint size = segmentEnd - segmentStart;
        seg.Data = new byte[size];
        for (uint i = 0; i < size; i++)
          seg.Data[i] = this.Bytes[segmentStart + i];
      } else {
        if (fakeMIO0) {
          seg.SegStart = segmentStart + uncompressedOffset;
          seg.IsMIO0 = false;
        } else {
          seg.IsMIO0 = true;
        }
        seg.Data =
            MIO0.mio0_decode(this.getSubArray_safe(this.Bytes, segmentStart,
                                                   segmentEnd - segmentStart))!;
      }

      this.setSegment(index, seg, areaID);
    }

    private void setSegment(uint index, SegBank seg, byte? areaID) {
      if (areaID != null) {
        if (!this.areaSegData.ContainsKey(areaID.Value)) {
          Dictionary<byte, SegBank> dic = new Dictionary<byte, SegBank>();
          this.areaSegData.Add(areaID.Value, dic);
        } else if (this.areaSegData[areaID.Value].ContainsKey((byte) index)) {
          this.areaSegData[areaID.Value].Remove((byte) index);
        }

        this.areaSegData[areaID.Value].Add((byte) index, seg);
      } else {
        if (this.segData.ContainsKey((byte) index)) {
          this.segData.Remove((byte) index);
        }

        this.segData.Add((byte) index, seg);
      }
    }

    public byte[]? getSegment(ushort seg, byte? areaID)
      => this.GetSegBank(seg, areaID)?.Data;

    private SegBank? GetSegBank(ushort seg, byte? areaID) {
      if (areaID != null &&
          this.areaSegData.ContainsKey(areaID.Value) &&
          this.areaSegData[areaID.Value].ContainsKey((byte) (seg))) {
        return this.areaSegData[areaID.Value][(byte) seg];
      }
      if (this.segData.ContainsKey((byte) seg)) {
        return this.segData[(byte) seg];
      }
      return null;
    }

    public uint decodeSegmentAddress(uint segOffset, byte? areaID) {
      // Console.WriteLine("Decoding segment address: " + segOffset.ToString("X8"));
      byte seg = (byte) (segOffset >> 24);

      if (this.GetSegBank(seg, areaID).IsMIO0)
        throw new ArgumentException(
            "Cannot decode segment address (0x" + segOffset.ToString("X8") +
            ") from MIO0 data. (decodeSegmentAddress 1)");
      uint off = segOffset & 0x00FFFFFF;
      return this.GetSegBank(seg, areaID).SegStart + off;
    }

    public uint decodeSegmentAddress(byte segment, uint offset, byte? areaID) {
      SegBank seg = this.GetSegBank(segment, areaID);

      if (seg.IsMIO0)
        throw new ArgumentException(
            "Cannot decode segment address (0x" + segment.ToString("X2") +
            offset.ToString("X6") +
            ") from MIO0 data. (decodeSegmentAddress 2)");
      return seg.SegStart + offset;
    }

    public uint decodeSegmentAddress_safe(byte segment,
                                          uint offset,
                                          byte? areaID) {
      SegBank seg = this.GetSegBank(segment, areaID);
      if (seg == null) return 0xFFFFFFFF;

      if (seg.IsMIO0)
        return 0xFFFFFFFF;
      return seg.SegStart + offset;
    }

    public byte[] getSubArray_safe(byte[]? arr, uint offset, long size) {
      if (arr == null || arr.Length <= offset)
        return new byte[size];
      if ((arr.Length - offset) < size)
        size = (arr.Length - offset);
      byte[] newArr = new byte[size];
      Array.Copy(arr, offset, newArr, 0, size);
      return newArr;
    }

    public short readHalfword(uint offset) {
      return (short) (this.Bytes[offset] << 8 | this.Bytes[offset + 1]);
    }

    public ushort readHalfwordUnsigned(uint offset) {
      return (ushort) this.readHalfword(offset);
    }

    public int readWord(uint offset) {
      return this.Bytes[0 + offset] << 24 | this.Bytes[1 + offset] << 16
                                          | this.Bytes[2 + offset] << 8 |
                                          this.Bytes[3 + offset];
    }

    public uint readWordUnsigned(uint offset) {
      return (uint) (this.Bytes[0 + offset] << 24 | this.Bytes[1 + offset] << 16
                                                  | this.Bytes[2 + offset] << 8 |
                                                  this.Bytes[3 + offset]);
    }

    public bool isSegmentMIO0(byte seg, byte? areaID) {
      SegBank segBank = this.GetSegBank(seg, areaID);
      if (segBank != null)
        return segBank.IsMIO0;
      else return false;
    }

    public bool testIfMIO0IsFake(uint startAddr, int compOff, int uncompOff) {
      if (uncompOff - compOff == 2) {
        if (this.readHalfwordUnsigned((uint) (startAddr + compOff)) == 0x0000)
          return true; // Detected fake MIO0 header
      }
      return false;
    }

    public void findAndSetSegment02() {
      AssemblyReader ar = new AssemblyReader();
      List<AssemblyReader.JAL_CALL> func_calls;
      SegBank seg = new SegBank();
      uint seg02_init;
      uint RAMtoROM;
      switch (this.Region) {
        default:
        case ROM_Region.NORTH_AMERICA:
          seg02_init = Globals.seg02_init_NA;
          RAMtoROM = Globals.RAMtoROM_NA;
          break;
        case ROM_Region.EUROPE:
          seg02_init = Globals.seg02_init_EU;
          RAMtoROM = Globals.RAMtoROM_EU;
          break;
        case ROM_Region.JAPAN:
          seg02_init = Globals.seg02_init_JP;
          RAMtoROM = Globals.RAMtoROM_JP;
          break;
        case ROM_Region.JAPAN_SHINDOU:
          seg02_init = Globals.seg02_init_JS;
          RAMtoROM = Globals.RAMtoROM_JS;
          break;
        case ROM_Region.CHINESE_IQUE:
          seg02_init = Globals.seg02_init_IQ;
          RAMtoROM = Globals.RAMtoROM_IQ;
          break;
      }

      func_calls = ar.findJALsInFunction(seg02_init, RAMtoROM, this.Bytes);
      for (int i = 0; i < func_calls.Count; i++) {
        if (func_calls[i].a0 == 0x2) {
          this.LocalMemoryConstants = this.LocalMemoryConstants with {
              Segment2 = new SliceSegmentChunk {
                  OffsetInRom = func_calls[i].a1,
                  Length = func_calls[i].a2 - func_calls[i].a1,
              }
          };
          Globals.MemoryConstants = this.LocalMemoryConstants;
          if (this.readWordUnsigned(func_calls[i].a1) == 0x4D494F30) {
            seg.IsMIO0 = true;
            this.Seg02_isFakeMIO0 = this.testIfMIO0IsFake(
                func_calls[i].a1,
                this.readWord(func_calls[i].a1 + 0x8),
                this.readWord(func_calls[i].a1 + 0xC)
            );
            seg.SegStart = func_calls[i].a1;
            this.Seg02_uncompressedOffset = this.readWordUnsigned(func_calls[i].a1 + 0xC);
          }
        }
      }

      this.setSegment(0x2, seg, null);
    }

    public Dictionary<string, ushort> levelIDs = new Dictionary<string, ushort> {
        {"[C01] Bob-omb Battlefield", 0x09},
        {"[C02] Whomp's Fortress", 0x18},
        {"[C03] Jolly Roger Bay", 0x0C},
        {"[C04] Cool Cool Mountain", 0x05},
        {"[C05] Big Boo's Haunt", 0x04},
        {"[C06] Hazy Maze Cave", 0x07},
        {"[C07] Lethal Lava Land", 0x16},
        {"[C08] Shifting Sand Land", 0x08},
        {"[C09] Dire Dire Docks", 0x17},
        {"[C10] Snowman's Land", 0x0A},
        {"[C11] Wet Dry World", 0x0B},
        {"[C12] Tall Tall Mountain", 0x24},
        {"[C13] Tiny Huge Island", 0x0D},
        {"[C14] Tick Tock Clock", 0x0E},
        {"[C15] Rainbow Ride", 0x0F},
        {"[OW1] Castle Grounds", 0x10},
        {"[OW2] Inside Castle", 0x06},
        {"[OW3] Castle Courtyard", 0x1A},
        {"[BC1] Bowser Course 1", 0x11},
        {"[BC2] Bowser Course 2", 0x13},
        {"[BC3] Bowser Course 3", 0x15},
        {"[MCL] Metal Cap", 0x1C},
        {"[WCL] Wing Cap", 0x1D},
        {"[VCL] Vanish Cap", 0x12},
        {"[BB1] Bowser Battle 1", 0x1E},
        {"[BB2] Bowser Battle 2", 0x21},
        {"[BB3] Bowser Battle 3", 0x22},
        {"[SC1] Secret Aquarium", 0x14},
        {"[SC2] Rainbow Clouds", 0x1F},
        {"[SC3] End Cake Picture", 0x19},
        {"[SlC] Peach's Secret Slide", 0x1B}
    };
  }

  public sealed class RomSm64SegmentSource(ROM rom) : ISm64SegmentSource {
    public bool TryLoadSegment(
        byte segment,
        uint romStart,
        uint romEnd,
        bool isCompressed,
        out Sm64SegmentData segmentData) {
      if (romStart >= romEnd || romStart >= rom.Bytes.Length) {
        segmentData = new Sm64SegmentData([]);
        return false;
      }

      var clampedEnd = (uint) Math.Min(romEnd, (uint) rom.Bytes.Length);
      if (!isCompressed) {
        var size = clampedEnd - romStart;
        var raw = new byte[size];
        Array.Copy(rom.Bytes, romStart, raw, 0, size);
        segmentData = new Sm64SegmentData(raw, romStart, false);
        return true;
      }

      var compressedSlice = rom.getSubArray_safe(
          rom.Bytes,
          romStart,
          clampedEnd - romStart);
      if (compressedSlice.Length >= 0x10 &&
          compressedSlice[0] == 0x4D &&
          compressedSlice[1] == 0x49 &&
          compressedSlice[2] == 0x4F &&
          compressedSlice[3] == 0x30) {
        var compOff = (int) ((compressedSlice[8] << 24) |
                             (compressedSlice[9] << 16) |
                             (compressedSlice[10] << 8) |
                             compressedSlice[11]);
        var uncompOff = (int) ((compressedSlice[12] << 24) |
                               (compressedSlice[13] << 16) |
                               (compressedSlice[14] << 8) |
                               compressedSlice[15]);
        var isFake = rom.testIfMIO0IsFake(romStart, compOff, uncompOff);
        var decoded = MIO0.mio0_decode(compressedSlice);
        if (decoded != null) {
          segmentData = new Sm64SegmentData(
              decoded,
              isFake ? romStart + (uint) uncompOff : 0,
              !isFake);
          return true;
        }
      }

      segmentData = new Sm64SegmentData([]);
      return false;
    }
  }

  class SegBank {
    public byte[] Data { get; set; } = null;
    public bool IsMIO0 { get; set; } = false;
    public uint SegStart { get; set; } = 0;
    public byte SegID { get; set; } = 0;
  }
}