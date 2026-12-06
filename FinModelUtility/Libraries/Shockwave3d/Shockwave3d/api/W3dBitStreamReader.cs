using System.Text;

namespace shockwave3d.api;

/// <summary>
/// Decodes Shockwave 3D compressed bitstreams (IFXBitStreamCompressedX).
/// </summary>
public sealed class W3dBitStreamReader {
  private static readonly int[] READ_COUNT_ = [
    4, 3, 2, 2, 1, 1, 1, 1,
    0, 0, 0, 0, 0, 0, 0, 0,
  ];

  private static readonly uint[] FAST_MASK_ = [
    0xFFFFFFFFu,
    0x7FFF7FFFu,
    0x3FFF3FFFu,
    0x1FFF1FFFu,
    0x0FFF0FFFu,
  ];

  private static readonly byte[] SWAP8_ = CreateSwap8Table_();

  private readonly uint[] words_;
  private int bitPos_;
  private uint high_ = 0xFFFF;
  private uint low_;
  private uint underflow_;

  private readonly Dictionary<uint, ContextHistogram> histograms_ = new();

  public W3dBitStreamReader(ReadOnlySpan<byte> payload) {
    int wordCount = (payload.Length + 3) / 4 + 4;
    this.words_ = new uint[wordCount];
    byte[] raw = new byte[wordCount * 4];
    payload.CopyTo(raw);
    Buffer.BlockCopy(raw, 0, this.words_, 0, raw.Length);
  }

  public int BitPosition => this.bitPos_;

  private static byte[] CreateSwap8Table_() {
    var table = new byte[256];
    for (int i = 0; i < 256; i++) {
      int r = 0;
      for (int b = 0; b < 8; b++) {
        if (((i >> b) & 1) != 0) {
          r |= 1 << (7 - b);
        }
      }
      table[i] = (byte) r;
    }
    return table;
  }

  private uint ReadBitAt_(int pos) {
    int wordIndex = pos >> 5;
    if ((uint) wordIndex >= (uint) this.words_.Length) {
      return 0;
    }
    return (this.words_[wordIndex] >> (pos & 31)) & 1u;
  }

  private uint Get16BitCode_() {
    uint b0 = this.ReadBitAt_(this.bitPos_);
    int p = this.bitPos_ + 1 + (int) this.underflow_;
    uint c = b0 << 15;
    for (int i = 0; i < 15; i++) {
      c |= this.ReadBitAt_(p + i) << (14 - i);
    }
    return c;
  }

  public byte ReadU8() {
    if (this.high_ == 0xFFFF && this.low_ == 0 && this.underflow_ == 0) {
      uint v = 0;
      for (int i = 0; i < 8; i++) {
        v |= this.ReadBitAt_(this.bitPos_ + i) << i;
      }
      this.bitPos_ += 8;
      return (byte) v;
    }

    return SWAP8_[this.ReadStatic_(0x500)];
  }

  public ushort ReadU16() => (ushort) (this.ReadU8() | (this.ReadU8() << 8));

  public uint ReadU32() => (uint) (this.ReadU16() | (this.ReadU16() << 16));

  public uint ReadU32(int bitCount) {
    uint value = 0;
    for (int i = 0; i < bitCount; i++) {
      uint bit;
      if (this.high_ == 0xFFFF && this.low_ == 0 && this.underflow_ == 0) {
        bit = this.ReadBitAt_(this.bitPos_++);
      } else {
        bit = this.ReadStatic_(0x402);
      }
      value |= bit << i;
    }
    return value;
  }

  public string ReadString() {
    ushort len = this.ReadU16();
    var bytes = new byte[len];
    for (int i = 0; i < len; i++) {
      bytes[i] = this.ReadU8();
    }
    return Encoding.ASCII.GetString(bytes);
  }

  public uint ReadCompressedU32(uint contextId) {
    if (contextId != 0 && contextId < 0x43FF) {
      uint sym = contextId > 0x400
          ? this.ReadStatic_(contextId)
          : this.ReadDynamic_(contextId);
      if (sym != 0) {
        return sym - 1;
      }
    }

    uint val = this.ReadU32();
    if (contextId >= 1 && contextId <= 0x400) {
      this.AddDynamicSymbol_(contextId, val + 1);
    }
    return val;
  }

  public byte ReadCompressedU8(uint contextId) {
    if (contextId != 0 && contextId < 0x43FF) {
      uint sym = contextId > 0x400
          ? this.ReadStatic_(contextId)
          : this.ReadDynamic_(contextId);
      if (sym != 0) {
        return (byte) (sym - 1);
      }
    }

    byte val = this.ReadU8();
    if (contextId >= 1 && contextId <= 0x400) {
      this.AddDynamicSymbol_(contextId, (uint) val + 1);
    }
    return val;
  }

  public ushort ReadCompressedU16(uint contextId) {
    if (contextId != 0 && contextId < 0x43FF) {
      uint sym = contextId > 0x400
          ? this.ReadStatic_(contextId)
          : this.ReadDynamic_(contextId);
      if (sym != 0) {
        return (ushort) (sym - 1);
      }
    }

    ushort val = this.ReadU16();
    if (contextId >= 1 && contextId <= 0x400) {
      this.AddDynamicSymbol_(contextId, (uint) val + 1);
    }
    return val;
  }

  private void AddDynamicSymbol_(uint contextId, uint symbol) {
    if (!this.histograms_.TryGetValue(contextId, out var hist)) {
      hist = new ContextHistogram();
      this.histograms_[contextId] = hist;
    }
    hist.Add(symbol);
  }

  private uint ReadStatic_(uint contextId) {
    uint c = this.Get16BitCode_();
    uint range = contextId - 0x400;
    uint totalRange = this.high_ - this.low_ + 1;
    uint count = ((c - this.low_ + 1) * range - 1) / totalRange;
    uint cumH = ((count + 1) * totalRange) / range;
    uint cumL = (count * totalRange) / range;
    this.high_ = this.low_ + cumH - 1;
    this.low_ = this.low_ + cumL;
    this.Renormalize_();
    return count;
  }

  private uint ReadDynamic_(uint contextId) {
    uint c = this.Get16BitCode_();
    if (!this.histograms_.TryGetValue(contextId, out var hist)) {
      hist = new ContextHistogram();
      this.histograms_[contextId] = hist;
    }

    uint tot = hist.Total;
    uint totalRange = this.high_ - this.low_ + 1;
    uint target = ((c - this.low_ + 1) * tot - 1) / totalRange;
    uint sym = hist.FindSymbol(target, out uint cumL, out uint cumH);
    this.high_ = this.low_ + (cumH * totalRange) / tot - 1;
    this.low_ = this.low_ + (cumL * totalRange) / tot;
    hist.Add(sym);
    this.Renormalize_();
    return sym;
  }

  private void Renormalize_() {
    uint comb = (this.low_ << 16) | this.high_;
    int sh = READ_COUNT_[((this.high_ ^ this.low_) >> 12) & 0xF];
    comb = ((comb & FAST_MASK_[sh]) << sh) | ((1u << sh) - 1);
    int sh2 = READ_COUNT_[(((comb >> 16) ^ comb) >> 12) & 0xF];
    comb = ((comb & FAST_MASK_[sh2]) << sh2) | ((1u << sh2) - 1);
    int bits = sh + sh2;

    uint top = comb & 0x80008000u;
    while (top == 0 || top == 0x80008000u) {
      comb = ((comb & 0xFFFF7FFFu) << 1) | 1u;
      bits++;
      top = comb & 0x80008000u;
    }

    if (bits > 0) {
      bits += (int) this.underflow_;
      this.underflow_ = 0;
    }

    int u = 0;
    while ((comb & 0x40004000u) == 0x40000000u) {
      comb = ((comb & 0x3FFF3FFFu) << 1) | 1u;
      u++;
    }

    comb |= top;
    this.underflow_ += (uint) u;
    this.low_ = comb >> 16;
    this.high_ = comb & 0xFFFF;
    this.bitPos_ += bits;
  }

  private sealed class ContextHistogram {
    private readonly List<ushort> counts_ = [1];
    public uint Total { get; private set; } = 1;

    public uint FindSymbol(uint target, out uint cumL, out uint cumH) {
      uint sum = 0;
      for (int i = 0; i < this.counts_.Count; i++) {
        uint next = sum + this.counts_[i];
        if (target < next) {
          cumL = sum;
          cumH = next;
          return (uint) i;
        }
        sum = next;
      }

      cumL = sum;
      cumH = sum;
      return 0;
    }

    public void Add(uint symbol) {
      while (this.counts_.Count <= (int) symbol) {
        this.counts_.Add(0);
      }

      this.counts_[(int) symbol]++;
      this.Total++;
      if (this.Total >= 0x1FFF) {
        uint newTot = 0;
        for (int i = 0; i < this.counts_.Count; i++) {
          if (this.counts_[i] > 1) {
            this.counts_[i] = (ushort) (this.counts_[i] >> 1);
          }
          newTot += this.counts_[i];
        }
        this.Total = newTot;
      }
    }
  }
}
