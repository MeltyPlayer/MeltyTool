using System.Numerics;


namespace vrml.schema;

public record OrientationInterpolatorNode : BNode {
  public (float, Quaternion)[] Keyframes { get; init; }
}

public record PositionInterpolatorNode : BNode {
  public (float, Vector3)[] Keyframes { get; init; }
}

public record TimeSensorNode : BNode {
  public float CycleInterval { get; init; } = 1;
  public bool Enabled { get; init; } = true;
  public bool Loop { get; init; }
}