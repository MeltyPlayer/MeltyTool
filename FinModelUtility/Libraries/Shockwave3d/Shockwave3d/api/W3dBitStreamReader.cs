using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace shockwave3d.api;

public sealed class W3dBitStreamReader {
  private const uint HALF_ = 0x8000;
  private const uint QUARTER_ = 0x4000;
  private const uint THREE_QUARTERS_ = 0xC000;
  private const uint MAX_FREQ_ = 0x3FFF; // 16383 max cumulative frequency

  private readonly byte[] data_;
  private int bitOffset_;

  private uint high_ = 0xFFFF;
  private uint low_ = 0x0000;
  private uint code_ = 0x0000;
  private uint underflowBits_ = 0;
  private bool initialized_ = false;

  private readonly Dictionary<uint, ContextHistogram> contexts_ = new();

  public W3dBitStreamReader(ReadOnlySpan<byte> payload) {
    // Pad to a 4-byte boundary so 32-bit word reads never overrun the end
    int paddedLen = (payload.Length + 3) & ~3;
    this.data_ = new byte[paddedLen + 8];
    payload.CopyTo(this.data_);
  }

  /// <summary>
  /// Reads an unsigned integer using a static unencoded bit-width (Context = 0).
  /// </summary>
  public uint ReadU32(int bitCount) {
    uint value = 0;
    for (int i = 0; i < bitCount; i++) {
      uint bit = this.DecodeSymbol_(contextId: 0);
      value |= (bit << i);
    }

    return value;
  }

  /// <summary>
  /// Reads an unsigned integer encoded with an adaptive arithmetic context (Context > 0).
  /// </summary>
  public uint ReadCompressedU32(uint contextId) {
    if (contextId == 0)
      throw new ArgumentException(
          "Use ReadU32(bitCount) for static context 0.");

    uint symbol = this.DecodeSymbol_(contextId);

    // In IFX/U3D, symbol 0 is an escape code indicating an unencoded 32-bit literal follows
    if (symbol == 0)
      return this.ReadU32(32);

    return symbol - 1;
  }

  /// <summary>
  /// Reads a signed integer using sign-magnitude encoding (1-bit sign + magnitude).
  /// </summary>
  public int ReadCompressedI32(uint signContextId, uint magContextId) {
    uint sign = this.DecodeSymbol_(signContextId);
    uint magnitude = this.ReadCompressedU32(magContextId);
    return sign != 0 ? -(int) magnitude : (int) magnitude;
  }

  private uint DecodeSymbol_(uint contextId) {
    if (!this.initialized_) {
      for (int i = 0; i < 16; i++)
        this.code_ = (this.code_ << 1) | this.ReadRawBit_();
      this.initialized_ = true;
    }

    uint range = (this.high_ - this.low_) + 1;
    uint symbol;

    if (contextId == 0) {
      // Static 50/50 binary context (raw bit through the arithmetic state machine)
      uint mid = this.low_ + (range >> 1) - 1;
      if (this.code_ <= mid) {
        symbol = 0;
        this.high_ = mid;
      } else {
        symbol = 1;
        this.low_ = mid + 1;
      }
    } else {
      var hist = this.GetOrCreateContext_(contextId);
      uint totalFreq = hist.TotalFrequency;
      uint scaledCode = ((this.code_ - this.low_ + 1) * totalFreq - 1) / range;

      symbol = hist.FindSymbol(scaledCode, out uint symLow, out uint symHigh);

      this.high_ = this.low_ + (range * symHigh) / totalFreq - 1;
      this.low_ = this.low_ + (range * symLow) / totalFreq;

      hist.IncrementSymbol(symbol);
    }

    this.Renormalize_();
    return symbol;
  }

  private void Renormalize_() {
    while (true) {
      if (this.high_ < HALF_) {
        // MSB of both _low and _high is 0; shift out
      } else if (this.low_ >= HALF_) {
        // MSB of both _low and _high is 1; subtract Half and shift out
        this.code_ -= HALF_;
        this.low_ -= HALF_;
        this.high_ -= HALF_;
      } else if (this.low_ >= QUARTER_ && this.high_ < THREE_QUARTERS_) {
        // Underflow straddling 0x8000; shift middle bits out
        this.code_ -= QUARTER_;
        this.low_ -= QUARTER_;
        this.high_ -= QUARTER_;
      } else {
        break;
      }

      this.low_ <<= 1;
      this.high_ = (this.high_ << 1) | 1;
      this.code_ = (this.code_ << 1) | this.ReadRawBit_();
    }
  }

  private uint ReadRawBit_() {
    // U3D / W3D reads 32-bit little-endian words LSB-first
    int wordIndex = this.bitOffset_ >> 5;
    int bitInWord = this.bitOffset_ & 31;
    this.bitOffset_++;

    uint word
        = BinaryPrimitives.ReadUInt32LittleEndian(this.data_.AsSpan(wordIndex * 4, 4));
    return (word >> bitInWord) & 1u;
  }

  private ContextHistogram GetOrCreateContext_(uint contextId) {
    if (!this.contexts_.TryGetValue(contextId, out var hist)) {
      hist = new ContextHistogram(MAX_FREQ_);
      this.contexts_[contextId] = hist;
    }

    return hist;
  }

  private sealed class ContextHistogram {
    private readonly uint maxFreq_;

    private readonly List<uint>
        freq_ = new() { 1 }; // Symbol 0 = Escape symbol (initial count 1)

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

      throw new InvalidOperationException(
          "Invalid arithmetic target frequency.");
    }

    public void IncrementSymbol(uint symbol) {
      while (this.freq_.Count <= symbol) {
        this.freq_.Add(1);
        this.TotalFrequency++;
      }

      this.freq_[(int) symbol]++;
      this.TotalFrequency++;

      // Halve all frequencies when TotalFrequency exceeds MaxFreq (16383)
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