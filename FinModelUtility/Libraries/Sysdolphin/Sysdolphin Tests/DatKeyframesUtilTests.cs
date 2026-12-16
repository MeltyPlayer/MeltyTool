using schema.binary;

using sysdolphin.schema.animation;

using Assert = NUnit.Framework.Assert;

namespace sysdolphin;

public sealed class DatKeyframesUtilTests {
  private sealed class TestDatKeyframes : IDatKeyframes {
    public required JointTrackType JointTrackType { get; init; }
    public int StartFrame => 0;
    public required byte ValueFlag { get; init; }
    public required byte TangentFlag { get; init; }
    public required uint DataLength { get; init; }
    public required uint DataOffset { get; init; }
    public LinkedList<DatKeyframe> Keyframes { get; } = [];
  }

  private static LinkedList<DatKeyframe> DecodeFloatTrack_(byte[] payload) {
    using var ms = new MemoryStream(payload);
    using var br = new SchemaBinaryReader(ms, Endianness.BigEndian);
    var keyframes = new LinkedList<DatKeyframe>();
    var track = new TestDatKeyframes {
        JointTrackType = JointTrackType.HSD_A_J_ROTX,
        ValueFlag = (byte) GXAnimDataFormat.Float,
        TangentFlag = (byte) GXAnimDataFormat.Float,
        DataLength = (uint) payload.Length,
        DataOffset = 0,
    };
    DatKeyframesUtil.ReadKeyframes(br, track, keyframes);
    return keyframes;
  }

  [Test]
  public void TestConstantHoldsFromValueAcrossInterval() {
    // 3 CON keys: (0: 1.0, dt=10), (10: 2.0, dt=20), (30: 3.0, dt=0)
    var ms = new MemoryStream();
    using (var bw = new BinaryWriter(ms)) {
      bw.Write((byte) 0x21); // count = 3, op = CON (1)
      bw.Write(1.0f);
      bw.Write((byte) 10);
      bw.Write(2.0f);
      bw.Write((byte) 20);
      bw.Write(3.0f);
      bw.Write((byte) 0);
    }

    var kfs = DecodeFloatTrack_(ms.ToArray()).ToArray();
    Assert.That(kfs, Has.Length.EqualTo(3));

    Assert.That(kfs[0].Frame, Is.EqualTo(0));
    Assert.That(kfs[0].OutgoingValue, Is.EqualTo(1.0f));
    Assert.That(kfs[0].OutgoingTangent, Is.Null);

    Assert.That(kfs[1].Frame, Is.EqualTo(10));
    Assert.That(kfs[1].IncomingValue, Is.EqualTo(1.0f));
    Assert.That(kfs[1].OutgoingValue, Is.EqualTo(2.0f));
    Assert.That(kfs[1].IncomingTangent, Is.Null);

    Assert.That(kfs[2].Frame, Is.EqualTo(30));
    Assert.That(kfs[2].IncomingValue, Is.EqualTo(2.0f));
    Assert.That(kfs[2].OutgoingValue, Is.EqualTo(3.0f));
  }

  [Test]
  public void TestSplineFollowedByConstantPreservesSplineCurve() {
    // SPL (0: v=0.0, t=0.5, dt=10) -> SLP (t_out=-0.25) -> CON (10: v=1.0, dt=5) -> CON (15: v=1.0, dt=0)
    var ms = new MemoryStream();
    using (var bw = new BinaryWriter(ms)) {
      bw.Write((byte) 0x04); // count = 1, op = SPL (4)
      bw.Write(0.0f);
      bw.Write(0.5f);
      bw.Write((byte) 10);

      bw.Write((byte) 0x05); // count = 1, op = SLP (5)
      bw.Write(-0.25f);

      bw.Write((byte) 0x11); // count = 2, op = CON (1)
      bw.Write(1.0f);
      bw.Write((byte) 5);
      bw.Write(1.0f);
      bw.Write((byte) 0);
    }

    var kfs = DecodeFloatTrack_(ms.ToArray()).ToArray();
    Assert.That(kfs, Has.Length.EqualTo(3));

    // Segment [0, 10] must remain a Hermite spline with (0.0, t=0.5) -> (1.0, t=-0.25).
    Assert.That(kfs[0].Frame, Is.EqualTo(0));
    Assert.That(kfs[0].OutgoingValue, Is.EqualTo(0.0f));
    Assert.That(kfs[0].OutgoingTangent, Is.EqualTo(0.5f));

    Assert.That(kfs[1].Frame, Is.EqualTo(10));
    Assert.That(kfs[1].IncomingValue, Is.EqualTo(1.0f));
    Assert.That(kfs[1].IncomingTangent, Is.EqualTo(-0.25f));
    Assert.That(kfs[1].OutgoingValue, Is.EqualTo(1.0f));
    Assert.That(kfs[1].OutgoingTangent, Is.Null);

    // Segment [10, 15] holds constant 1.0.
    Assert.That(kfs[2].Frame, Is.EqualTo(15));
    Assert.That(kfs[2].IncomingValue, Is.EqualTo(1.0f));
    Assert.That(kfs[2].OutgoingValue, Is.EqualTo(1.0f));
    Assert.That(kfs[2].IncomingTangent, Is.Null);
  }
}
