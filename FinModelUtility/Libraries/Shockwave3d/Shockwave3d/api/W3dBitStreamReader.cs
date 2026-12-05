using System.Buffers.Binary;

namespace shockwave3d.api;

public sealed class W3dBitStreamReader {
  private const uint HALF_ = 0x8000;
  private const uint QUARTER_ = 0x4000;
  private const uint THREE_QUARTERS_ = 0xC000;
  private const uint MAX_FREQ_ = 0x1FFF;
  private const uint MAX_SYMBOL_ = 0xFFFF;

  private readonly byte[] data_;
  private int bitOffset_;

  private uint high_ = 0xFFFF;
  private uint low_ = 0x0000;
  private uint code_ = 0x0000;
  private bool initialized_ = false;

  private readonly Dictionary<uint, ContextHistogram> escapedContexts_ = new();
  private readonly Dictionary<uint, BoundedIndexHistogram> indexContexts_ = new();

  public W3dBitStreamReader(ReadOnlySpan<byte> payload) {
    int paddedLen = (payload.Length + 3) & ~3;
    this.data_ = new byte[paddedLen + 8];
    payload.CopyTo(this.data_);
  }

  /// <summary>
  /// Reads a value through the static 50/50 binary context (Context = 0).
  /// </summary>
  public uint ReadU32(int bitCount) {
    uint value = 0;
    for (int i = 0; i < bitCount; i++) {
      uint bit = this.DecodeStaticBit_();
      value |= (bit << i);
    }

    return value;
  }

  /// <summary>
  /// Reads an unbounded unsigned integer using an adaptive escape-coded context (Context > 0).
  /// </summary>
  public uint ReadCompressedU32(uint contextId) {
    if (contextId == 0)
      throw new ArgumentException("Use ReadU32(bitCount) for static context 0.");

    var hist = this.GetOrCreateEscapedContext_(contextId);
    uint symbol = this.DecodeFromHistogram_(hist);

    // Symbol 0 is the escape code: read a little-endian 32-bit literal.
    if (symbol == 0) {
      uint literal = this.ReadStaticByte_();
      literal |= (uint) this.ReadStaticByte_() << 8;
      literal |= (uint) this.ReadStaticByte_() << 16;
      literal |= (uint) this.ReadStaticByte_() << 24;
      hist.IncrementSymbol(literal + 1);
      return literal;
    }

    hist.IncrementSymbol(symbol);
    return symbol - 1;
  }

  public uint ReadCompressedU8(uint contextId) {
    if (contextId == 0)
      throw new ArgumentException("Context 0 is reserved for static bit reads.");

    var hist = this.GetOrCreateEscapedContext_(contextId);
    uint symbol = this.DecodeFromHistogram_(hist);
    if (symbol == 0) {
      uint literal = this.ReadStaticByte_();
      hist.IncrementSymbol(literal + 1);
      return literal;
    }

    hist.IncrementSymbol(symbol);
    return symbol - 1;
  }

  public ushort ReadCompressedU16(uint contextId) {
    if (contextId == 0)
      throw new ArgumentException("Context 0 is reserved for static bit reads.");

    var hist = this.GetOrCreateEscapedContext_(contextId);
    uint symbol = this.DecodeFromHistogram_(hist);
    if (symbol == 0) {
      ushort literal = this.ReadStaticByte_();
      literal |= (ushort) (this.ReadStaticByte_() << 8);
      hist.IncrementSymbol((uint) literal + 1);
      return literal;
    }

    hist.IncrementSymbol(symbol);
    return checked((ushort) (symbol - 1));
  }

  /// <summary>
  /// Reads an index in [0, symbolCount - 1] using a bounded adaptive context.
  /// </summary>
  public uint ReadDynamicIndex(uint contextId, int symbolCount) {
    if (symbolCount <= 1)
      return 0;

    var hist = this.GetOrCreateIndexContext_(contextId, symbolCount);
    uint symbol = this.DecodeFromHistogram_(hist);
    hist.IncrementSymbol(symbol);
    return symbol;
  }

  /// <summary>
  /// Reads an index in [0, symbolCount - 1] using a static uniform context.
  /// </summary>
  public uint ReadStaticIndex(int symbolCount) {
    if (symbolCount <= 0)
      throw new ArgumentOutOfRangeException(nameof(symbolCount));
    if (symbolCount == 1)
      return 0;

    this.EnsureInitialized_();
    uint totalFreq = (uint) symbolCount;
    uint range = (this.high_ - this.low_) + 1;
    uint symbol = ((this.code_ - this.low_ + 1) * totalFreq - 1) / range;
    if (symbol >= totalFreq)
      throw new InvalidDataException("Decoded index is outside its static context.");

    uint symLow = symbol;
    uint symHigh = symbol + 1;
    this.high_ = this.low_ + (range * symHigh) / totalFreq - 1;
    this.low_ = this.low_ + (range * symLow) / totalFreq;
    this.Renormalize_();
    return symbol;
  }

  private void EnsureInitialized_() {
    if (this.initialized_)
      return;

    for (int i = 0; i < 16; i++)
      this.code_ = (this.code_ << 1) | this.ReadRawBitAt_(this.bitOffset_ + i);

    this.initialized_ = true;
  }

  private byte ReadStaticByte_() {
    if (this.high_ == 0xFFFF && this.low_ == 0)
      return this.ReadRawByte_();

    uint symbol = this.ReadStaticIndex(256);
    byte value = 0;
    for (int bit = 0; bit < 8; bit++)
      value |= (byte) (((symbol >> bit) & 1u) << (7 - bit));
    return value;
  }

  private byte ReadRawByte_() {
    byte value = 0;
    for (int bit = 0; bit < 8; bit++)
      value |= (byte) (this.ReadRawBit_() << bit);

    this.code_ = 0;
    this.initialized_ = false;
    return value;
  }

  private uint DecodeStaticBit_() {
    this.EnsureInitialized_();

    uint range = (this.high_ - this.low_) + 1;
    uint mid = this.low_ + (range >> 1) - 1;
    uint bit;

    if (this.code_ <= mid) {
      bit = 0;
      this.high_ = mid;
    } else {
      bit = 1;
      this.low_ = mid + 1;
    }

    this.Renormalize_();
    return bit;
  }

  private uint DecodeFromHistogram_(IHistogram hist) {
    this.EnsureInitialized_();

    uint range = (this.high_ - this.low_) + 1;
    uint totalFreq = hist.TotalFrequency;
    uint scaledCode = ((this.code_ - this.low_ + 1) * totalFreq - 1) / range;

    uint symbol = hist.FindSymbol(scaledCode, out uint symLow, out uint symHigh);

    this.high_ = this.low_ + (range * symHigh) / totalFreq - 1;
    this.low_ = this.low_ + (range * symLow) / totalFreq;

    this.Renormalize_();
    return symbol;
  }

  private void Renormalize_() {
    while (true) {
      if (this.high_ < HALF_) {
        // MSB is 0
      } else if (this.low_ >= HALF_) {
        this.code_ -= HALF_;
        this.low_ -= HALF_;
        this.high_ -= HALF_;
      } else if (this.low_ >= QUARTER_ && this.high_ < THREE_QUARTERS_) {
        this.code_ -= QUARTER_;
        this.low_ -= QUARTER_;
        this.high_ -= QUARTER_;
      } else {
        break;
      }

      this.low_ <<= 1;
      this.high_ = (this.high_ << 1) | 1;
      this.bitOffset_++;
      this.code_ = (this.code_ << 1) |
                   this.ReadRawBitAt_(this.bitOffset_ + 15);
    }
  }

  private uint ReadRawBit_() {
    return this.ReadRawBitAt_(this.bitOffset_++);
  }

  private uint ReadRawBitAt_(int bitOffset) {
    // IFXBitStreamX stores bits LSB-first within each little-endian 32-bit word.
    int wordIndex = bitOffset >> 5;
    if ((uint) wordIndex >= (uint) (this.data_.Length / sizeof(uint)))
      throw new InvalidDataException("The W3D bitstream ended unexpectedly.");

    int bitInWord = bitOffset & 31;
    uint word = BinaryPrimitives.ReadUInt32LittleEndian(
      this.data_.AsSpan(wordIndex * 4, 4));
    return (word >> bitInWord) & 1u;
  }

  private ContextHistogram GetOrCreateEscapedContext_(uint contextId) {
    if (!this.escapedContexts_.TryGetValue(contextId, out var hist)) {
      hist = new ContextHistogram(MAX_FREQ_);
      this.escapedContexts_[contextId] = hist;
    }
    return hist;
  }

  private BoundedIndexHistogram GetOrCreateIndexContext_(uint contextId, int symbolCount) {
    if (!this.indexContexts_.TryGetValue(contextId, out var hist)) {
      hist = new BoundedIndexHistogram(MAX_FREQ_, symbolCount);
      this.indexContexts_[contextId] = hist;
    } else {
      hist.EnsureSymbolCount(symbolCount);
    }
    return hist;
  }

  private interface IHistogram {
    uint TotalFrequency { get; }
    uint FindSymbol(uint target, out uint symLow, out uint symHigh);
  }

  private sealed class ContextHistogram : IHistogram {
    private readonly uint maxFreq_;
    private readonly List<uint> freq_ = new() { 1 }; // Symbol 0 = Escape

    public uint TotalFrequency { get; private set; } = 1;

    public ContextHistogram(uint maxFreq) => this.maxFreq_ = maxFreq;

    public uint FindSymbol(uint target, out uint symLow, out uint symHigh) {
      uint cumulative = 0;
      for (int i = 0; i < this.freq_.Count; i++) {
        uint f = this.freq_[i];
        if (target < cumulative + f) {
          symLow = cumulative;
          symHigh = cumulative + f;
          return (uint) i;
        }
        cumulative += f;
      }
      throw new InvalidOperationException("Invalid arithmetic target frequency.");
    }

    public void IncrementSymbol(uint symbol) {
      if (symbol > MAX_SYMBOL_)
        return;

      this.NormalizeIfNeeded_();
      while (this.freq_.Count <= symbol)
        this.freq_.Add(0);

      this.freq_[(int) symbol]++;
      this.TotalFrequency++;
    }

    private void NormalizeIfNeeded_() {
      if (this.TotalFrequency < this.maxFreq_)
        return;

      this.TotalFrequency = 0;
      for (int i = 0; i < this.freq_.Count; i++) {
        this.freq_[i] >>= 1;
        this.TotalFrequency += this.freq_[i];
      }

      this.freq_[0]++;
      this.TotalFrequency++;
    }
  }

  private sealed class BoundedIndexHistogram : IHistogram {
    private readonly uint maxFreq_;
    private readonly List<uint> freq_ = new();

    public uint TotalFrequency { get; private set; }

    public BoundedIndexHistogram(uint maxFreq, int initialSymbolCount) {
      this.maxFreq_ = maxFreq;
      this.EnsureSymbolCount(initialSymbolCount);
    }

    public void EnsureSymbolCount(int count) {
      while (this.freq_.Count < count) {
        this.freq_.Add(1);
        this.TotalFrequency++;
      }
    }

    public uint FindSymbol(uint target, out uint symLow, out uint symHigh) {
      uint cumulative = 0;
      for (int i = 0; i < this.freq_.Count; i++) {
        uint f = this.freq_[i];
        if (target < cumulative + f) {
          symLow = cumulative;
          symHigh = cumulative + f;
          return (uint)i;
        }
        cumulative += f;
      }
      throw new InvalidOperationException("Invalid index target frequency.");
    }

    public void IncrementSymbol(uint symbol) {
      this.freq_[(int)symbol]++;
      this.TotalFrequency++;

      if (this.TotalFrequency >= this.maxFreq_) {
        this.TotalFrequency = 0;
        for (int i = 0; i < this.freq_.Count; i++) {
          this.freq_[i] = (this.freq_[i] + 1) >> 1;
          this.TotalFrequency += this.freq_[i];
        }
      }
    }
  }
}
