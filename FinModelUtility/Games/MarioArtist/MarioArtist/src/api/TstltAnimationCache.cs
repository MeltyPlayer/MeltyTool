using System;
using System.Collections.Generic;
using System.Linq;

using fin.model;

namespace marioartist.api;

internal sealed class TstltRigKey : IEquatable<TstltRigKey> {
  private readonly uint flipMask_;
  private readonly uint presentMask_;
  private readonly BoneParentChainInfo[] parentInfos_;
  private readonly int hashCode_;

  private TstltRigKey(
      uint flipMask,
      uint presentMask,
      BoneParentChainInfo[] parentInfos) {
    this.flipMask_ = flipMask;
    this.presentMask_ = presentMask;
    this.parentInfos_ = parentInfos;

    var hash = new HashCode();
    hash.Add(flipMask);
    hash.Add(presentMask);
    foreach (var info in parentInfos) {
      hash.Add(info);
    }
    this.hashCode_ = hash.ToHashCode();
  }

  public static TstltRigKey Create(
      IEnumerable<int> indices,
      IReadOnlyBone?[] bones,
      bool[] isFlipped,
      BoneParentChainInfo[] parentInfos) {
    uint flipMask = 0;
    uint presentMask = 0;
    foreach (var i in indices) {
      if (bones[i] != null) {
        presentMask |= 1u << i;
        if (isFlipped[i]) {
          flipMask |= 1u << i;
        }
      }
    }

    return new TstltRigKey(flipMask, presentMask, parentInfos);
  }

  public bool Equals(TstltRigKey? other)
    => other != null &&
       this.flipMask_ == other.flipMask_ &&
       this.presentMask_ == other.presentMask_ &&
       this.parentInfos_.AsSpan().SequenceEqual(other.parentInfos_);

  public override bool Equals(object? obj) => this.Equals(obj as TstltRigKey);
  public override int GetHashCode() => this.hashCode_;
}

internal sealed class TstltAnimationCache<TValue> {
  private readonly object lock_ = new();
  private (string SourcePath, TstltRigKey RigKey, TValue Value)? entry_;

  public TValue GetOrCreate(
      string sourcePath,
      TstltRigKey rigKey,
      Func<TValue> factory) {
    lock (this.lock_) {
      if (this.entry_ is { } cached &&
          cached.SourcePath == sourcePath &&
          cached.RigKey.Equals(rigKey)) {
        return cached.Value;
      }

      var value = factory();
      this.entry_ = (sourcePath, rigKey, value);
      return value;
    }
  }
}

