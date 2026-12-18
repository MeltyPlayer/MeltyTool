using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace fin.data.indexable;

internal struct IndexedBitSet {
  private ulong[]? words_;

  public IndexedBitSet(int capacity = 0) {
    this.words_ = capacity > 0 ? new ulong[(capacity + 63) >> 6] : [];
  }

  public readonly IndexedBitSet Clone()
    => new() {
        words_ = this.words_ is { Length: > 0 } words
            ? (ulong[]) words.Clone()
            : [],
    };

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public readonly bool Contains(int index) {
    var wordIndex = index >> 6;
    var words = this.words_;
    return words != null &&
           (uint) wordIndex < (uint) words.Length &&
           (words[wordIndex] & (1UL << index)) != 0;
  }

  public void EnsureCapacity(int capacity) {
    var requiredWords = (capacity + 63) >> 6;
    var currentLength = this.words_?.Length ?? 0;
    if (requiredWords > currentLength) {
      var newLength = currentLength == 0
          ? requiredWords
          : Math.Max(requiredWords, currentLength * 2);
      Array.Resize(ref this.words_, newLength);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Set(int index) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);

    var wordIndex = index >> 6;
    if (this.words_ == null || wordIndex >= this.words_.Length) {
      this.EnsureCapacity(index + 1);
    }

    var mask = 1UL << index;
    ref var word = ref this.words_![wordIndex];
    var existed = (word & mask) != 0;
    word |= mask;
    return !existed;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Clear(int index) {
    var wordIndex = index >> 6;
    var words = this.words_;
    if (words == null || (uint) wordIndex >= (uint) words.Length) {
      return false;
    }

    var mask = 1UL << index;
    ref var word = ref words[wordIndex];
    var existed = (word & mask) != 0;
    word &= ~mask;
    return existed;
  }

  public void ClearAll() {
    if (this.words_ != null) {
      Array.Clear(this.words_);
    }
  }

  public readonly Enumerator GetEnumerator() => new(this.words_ ?? []);

  public struct Enumerator(ulong[] words) {
    private int wordIndex_ = 0;
    private ulong currentWord_ = words.Length > 0 ? words[0] : 0;

    public int Current { get; private set; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool MoveNext() {
      while (this.currentWord_ == 0) {
        if (++this.wordIndex_ >= words.Length) {
          return false;
        }

        this.currentWord_ = words[this.wordIndex_];
      }

      var bit = BitOperations.TrailingZeroCount(this.currentWord_);
      this.Current = (this.wordIndex_ << 6) + bit;
      this.currentWord_ &= this.currentWord_ - 1;
      return true;
    }
  }
}
