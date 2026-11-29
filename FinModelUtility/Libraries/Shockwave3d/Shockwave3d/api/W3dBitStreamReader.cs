using System.Buffers.Binary;

namespace shockwave3d.api;

public sealed class W3dBitStreamReader {
  private const uint Half = 0x8000;
  private const uint Quarter = 0x4000;
  private const uint ThreeQuarters = 0xC000;
  private const uint MaxFreq = 0x3FFF; // 16383 max cumulative frequency

  private readonly byte[] _data;
  private int _bitOffset;

  private uint _high = 0xFFFF;
  private uint _low = 0x0000;
  private uint _code = 0x0000;
  private uint _underflowBits = 0;
  private bool _initialized = false;

  private readonly Dictionary<uint, ContextHistogram> _contexts = new();

  public W3dBitStreamReader(ReadOnlySpan<byte> payload) {
    // Pad to a 4-byte boundary so 32-bit word reads never overrun the end
    int paddedLen = (payload.Length + 3) & ~3;
    _data = new byte[paddedLen + 8];
    payload.CopyTo(_data);
  }

  /// <summary>
  /// Reads an unsigned integer using a static unencoded bit-width (Context = 0).
  /// </summary>
  public uint ReadU32(int bitCount) {
    uint value = 0;
    for (int i = 0; i < bitCount; i++) {
      uint bit = DecodeSymbol(contextId: 0);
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

    uint symbol = DecodeSymbol(contextId);

    // In IFX/U3D, symbol 0 is an escape code indicating an unencoded 32-bit literal follows
    if (symbol == 0)
      return ReadU32(32);

    return symbol - 1;
  }

  /// <summary>
  /// Reads a signed integer using sign-magnitude encoding (1-bit sign + magnitude).
  /// </summary>
  public int ReadCompressedI32(uint signContextId, uint magContextId) {
    uint sign = DecodeSymbol(signContextId);
    uint magnitude = ReadCompressedU32(magContextId);
    return sign != 0 ? -(int) magnitude : (int) magnitude;
  }

  private uint DecodeSymbol(uint contextId) {
    if (!_initialized) {
      for (int i = 0; i < 16; i++)
        _code = (_code << 1) | ReadRawBit();
      _initialized = true;
    }

    uint range = (_high - _low) + 1;
    uint symbol;

    if (contextId == 0) {
      // Static 50/50 binary context (raw bit through the arithmetic state machine)
      uint mid = _low + (range >> 1) - 1;
      if (_code <= mid) {
        symbol = 0;
        _high = mid;
      } else {
        symbol = 1;
        _low = mid + 1;
      }
    } else {
      var hist = GetOrCreateContext(contextId);
      uint totalFreq = hist.TotalFrequency;
      uint scaledCode = ((_code - _low + 1) * totalFreq - 1) / range;

      symbol = hist.FindSymbol(scaledCode, out uint symLow, out uint symHigh);

      _high = _low + (range * symHigh) / totalFreq - 1;
      _low = _low + (range * symLow) / totalFreq;

      hist.IncrementSymbol(symbol);
    }

    Renormalize();
    return symbol;
  }

  private void Renormalize() {
    while (true) {
      if (_high < Half) {
        // MSB of both _low and _high is 0; shift out
      } else if (_low >= Half) {
        // MSB of both _low and _high is 1; subtract Half and shift out
        _code -= Half;
        _low -= Half;
        _high -= Half;
      } else if (_low >= Quarter && _high < ThreeQuarters) {
        // Underflow straddling 0x8000; shift middle bits out
        _code -= Quarter;
        _low -= Quarter;
        _high -= Quarter;
      } else {
        break;
      }

      _low <<= 1;
      _high = (_high << 1) | 1;
      _code = (_code << 1) | ReadRawBit();
    }
  }

  private uint ReadRawBit() {
    // U3D / W3D reads 32-bit little-endian words LSB-first
    int wordIndex = _bitOffset >> 5;
    int bitInWord = _bitOffset & 31;
    _bitOffset++;

    uint word
        = BinaryPrimitives.ReadUInt32LittleEndian(
            _data.AsSpan(wordIndex * 4, 4));
    return (word >> bitInWord) & 1u;
  }

  private ContextHistogram GetOrCreateContext(uint contextId) {
    if (!_contexts.TryGetValue(contextId, out var hist)) {
      hist = new ContextHistogram(MaxFreq);
      _contexts[contextId] = hist;
    }

    return hist;
  }

  private sealed class ContextHistogram {
    private readonly uint _maxFreq;

    private readonly List<uint>
        _freq = new() { 1 }; // Symbol 0 = Escape symbol (initial count 1)

    public uint TotalFrequency { get; private set; } = 1;

    public ContextHistogram(uint maxFreq) => _maxFreq = maxFreq;

    public uint FindSymbol(uint target, out uint symLow, out uint symHigh) {
      uint cumulative = 0;
      for (int i = 0; i < _freq.Count; i++) {
        uint f = _freq[i];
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
      while (_freq.Count <= symbol) {
        _freq.Add(1);
        TotalFrequency++;
      }

      _freq[(int) symbol]++;
      TotalFrequency++;

      // Halve all frequencies when TotalFrequency exceeds MaxFreq (16383)
      if (TotalFrequency >= _maxFreq) {
        TotalFrequency = 0;
        for (int i = 0; i < _freq.Count; i++) {
          _freq[i] = (_freq[i] + 1) >> 1;
          TotalFrequency += _freq[i];
        }
      }
    }
  }
}