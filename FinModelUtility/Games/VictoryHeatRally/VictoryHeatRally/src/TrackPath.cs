using System.Numerics;

using CommunityToolkit.Diagnostics;

namespace vhr;

public sealed class TrackPath(IReadOnlyList<TrackNode> nodes) {
  // Value of `obj_track.seg` in data.win.
  private const float SEG_HEIGHT_OFFSET = 48f;

  /// <summary>
  ///   Computes world position matching GameMaker's <c>track_position</c>.
  /// </summary>
  public Vector3 GetTranslationAtOffset(int position, float xOffset) {
    Guard.IsGreaterThan(nodes.Count, 0);

    var nodeCount = nodes.Count;
    var nodeIndex = ((position % nodeCount) + nodeCount) % nodeCount;
    var node = nodes[nodeIndex];

    var forwardAngleRad = node.ForwardAngleDegrees * MathF.PI / 180f;
    var sideAngleRad = forwardAngleRad + MathF.PI / 2f;
    var tiltAngleRad = node.TiltDegrees * MathF.PI / 180f;
    var atilt = MathF.Abs(MathF.Cos(tiltAngleRad));

    var gmX = node.Translation.X + xOffset * MathF.Cos(sideAngleRad) * atilt;
    var gmY = node.Translation.Z - xOffset * MathF.Sin(sideAngleRad) * atilt;
    var gmZ = (-node.Translation.Y - SEG_HEIGHT_OFFSET) -
              xOffset * MathF.Sin(tiltAngleRad);

    return new Vector3(gmX, -gmZ, gmY);
  }

  /// <summary>
  ///   Computes world position matching GameMaker's <c>track_position_percent</c>.
  /// </summary>
  public Vector3 GetTranslationAtOffsetPercent(int position,
                                               float xOffsetPercent) {
    Guard.IsGreaterThan(nodes.Count, 0);

    var nodeCount = nodes.Count;
    var nodeIndex = ((position % nodeCount) + nodeCount) % nodeCount;
    var xOffset = nodes[nodeIndex].Width * xOffsetPercent;
    return this.GetTranslationAtOffset(nodeIndex, xOffset);
  }
}