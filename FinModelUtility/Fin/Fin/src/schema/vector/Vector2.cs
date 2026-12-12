using System;

using schema.binary;

namespace fin.schema.vector;

public abstract class BVector2<T> {
  public T X { get; set; }
  public T Y { get; set; }

  public T this[int index] {
    get => index switch {
        0 => this.X,
        1 => this.Y,
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, null)
    };
    set {
      switch (index) {
        case 0: {
          this.X = value;
          break;
        }
        case 1: {
          this.Y = value;
          break;
        }
        default: throw new ArgumentOutOfRangeException();
      }
    }
  }

  public void Set(T x, T y) {
    this.X = x; 
    this.Y = y;
  }

  public override string ToString() => $"{{{this.X}, {this.Y}}}";
}

[BinarySchema]
public sealed partial class Vector2i : BVector2<int>, IBinaryConvertible;

[BinarySchema]
public sealed partial class Vector2s : BVector2<short>, IBinaryConvertible;