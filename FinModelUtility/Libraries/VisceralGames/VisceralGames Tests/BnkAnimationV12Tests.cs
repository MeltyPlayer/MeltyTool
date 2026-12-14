using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.io;
using fin.model.impl;

using Assert = NUnit.Framework.Assert;

namespace visceral.api;

public sealed class BnkAnimationV12Tests {
  [Test]
  public void TestReadV12Type4ExpMapAndOverlappingChunks() {
    const uint rcbHash = 0x86f73c10;
    const uint frameCount = 5;

    var rcbBytes = BuildMinimalRcb(rcbHash, bitMaskLength: 2, bitMask: [0b0000_0011]);
    var bnkBytes = BuildV12Type4Bnk(rcbHash, frameCount);

    var rcbPath = Path.GetTempFileName();
    var bnkPath = Path.GetTempFileName();
    try {
      File.WriteAllBytes(rcbPath, rcbBytes);
      File.WriteAllBytes(bnkPath, bnkBytes);

      var model = new ModelImpl {
          FileBundle = null!,
          Files = new HashSet<IReadOnlyStandaloneFile>(),
      };
      var root = model.Skeleton.Root.AddRoot(0, 0, 0);
      var bones = new[] {
          root,
          root.AddChild(0, 0, 0),
      };

      new BnkReader().ReadBnk(
          model,
          new FinFile(bnkPath),
          new FinFile(rcbPath),
          bones);

      Assert.That(model.AnimationManager.Animations, Has.Count.EqualTo(1));
      var anim = model.AnimationManager.Animations[0];
      Assert.That(anim.Name, Is.EqualTo("v12_test"));
      Assert.That(anim.FrameCount, Is.EqualTo((int) frameCount));

      // Bone 0: standalone singleton exp-map (0, PI/2, 0) -> (0, 1, 0, 0) and scale (1, 1, 1)
      var track0 = anim.BoneTracks[bones[0]];
      var rot0 = (ICombinedQuaternionKeyframes<Keyframe<Quaternion>>) track0.Rotations!;
      var q0 = rot0.Definitions[0].ValueIn;
      Assert.That(q0.X, Is.EqualTo(0f).Within(1e-4f));
      Assert.That(q0.Y, Is.EqualTo(1f).Within(1e-4f));
      Assert.That(q0.Z, Is.EqualTo(0f).Within(1e-4f));
      Assert.That(q0.W, Is.EqualTo(0f).Within(1e-4f));

      var scale0 = (ISeparateVector3Keyframes<Keyframe<float>>) track0.Scales!;
      Assert.That(scale0.Axes[0].Definitions[0].ValueIn, Is.EqualTo(1f).Within(1e-5f));

      // Bone 1: overlapping posX chunks: len=3 ([10, 11, 12] at frames 0,1,2) + len=3 ([12, 13, 14] at frames 2,3,4)
      var track1 = anim.BoneTracks[bones[1]];
      var trans1 = (ISeparateVector3Keyframes<Keyframe<float>>) track1.Translations!;
      var posX = trans1.Axes[0];
      Assert.That(posX.Definitions[0].ValueIn, Is.EqualTo(10f).Within(1e-4f));
      Assert.That(posX.Definitions[1].ValueIn, Is.EqualTo(11f).Within(1e-4f));
      Assert.That(posX.Definitions[2].ValueIn, Is.EqualTo(12f).Within(1e-4f));
      Assert.That(posX.Definitions[3].ValueIn, Is.EqualTo(13f).Within(1e-4f));
      Assert.That(posX.Definitions[4].ValueIn, Is.EqualTo(14f).Within(1e-4f));
    } finally {
      File.Delete(rcbPath);
      File.Delete(bnkPath);
    }
  }

  private static byte[] BuildMinimalRcb(
      uint defHash,
      uint bitMaskLength,
      byte[] bitMask) {
    using var ms = new MemoryStream();
    using var bw = new BinaryWriter(ms);
    bw.Write(new byte[0x40]);
    ms.Position = 0x20;
    bw.Write(1u);
    bw.Write(0x40u);
    ms.Position = 0x40;
    bw.Write(defHash);
    bw.Write(0x48u);
    bw.Write(0x50u);
    bw.Write(bitMaskLength);
    bw.Write(bitMask);
    return ms.ToArray();
  }

  private static void WriteOverlappingFloat(BinaryWriter bw, float value) {
    Span<byte> bytes = stackalloc byte[4];
    BitConverter.TryWriteBytes(bytes, value);
    // Low byte comes from the high byte of the preceding command/chunk ushort.
    bw.Write(bytes[1..]);
  }

  private static byte[] BuildV12Type4Bnk(uint rcbHash, uint frameCount) {
    using var ms = new MemoryStream();
    using var bw = new BinaryWriter(ms);
    bw.Write(new byte[0x400]);

    ms.Position = 0x24;
    bw.Write(1u);
    bw.Write(0x50u);
    ms.Position = 0x50;
    bw.Write(0x60u);

    ms.Position = 0x60;
    bw.Write(0x70u);
    bw.Write(0x80u);
    ms.Position = 0x70;
    bw.Write("v12_test\0"u8);

    // MaybeBone ROOT (0x02) -> 0x90
    ms.Position = 0x80;
    bw.Write((byte) 0x02);
    bw.Write((byte) 1);
    bw.Write((byte) 0);
    bw.Write((byte) 0);
    bw.Write(0u);
    bw.Write(0u);
    bw.Write(0x90u);

    // MaybeBone ANIMATED (0x16) -> 0x100
    ms.Position = 0x90;
    bw.Write((byte) 0x16);
    bw.Write((byte) 0);
    bw.Write((byte) 1);
    bw.Write((byte) 0);
    bw.Write(0u);
    bw.Write(0u);
    bw.Write(0x100u);

    // v0xC AnimationData header at 0x100
    const uint animData = 0x100;
    ms.Position = animData + 0x04;
    bw.Write(0xCu);       // version = 0xC
    bw.Write(frameCount); // standaloneCommandPrefix / frameCount
    ms.Position = animData + 0x18;
    bw.Write(rcbHash);
    ms.Position = animData + 0x2C;
    bw.Write(4u); // subtype = 4 (exp-map, block byte size, bit 31 = 0 => 10 axes/bone)

    ms.Position = animData + 0x40;
    var prefix = (ushort) (frameCount << 4);
    // Bone 0 (10 axes): exp-map (0, PI/2, 0, 0), pos (0,0,0), scale (1,1,1)
    bw.Write((ushort) (prefix | 0xC)); // rotX = 0
    bw.Write((ushort) (prefix | 0x0)); // rotY = ONLY_KEYFRAME (PI/2)
    WriteOverlappingFloat(bw, MathF.PI / 2f);
    bw.Write((ushort) (prefix | 0xC)); // rotZ = 0
    bw.Write((ushort) (prefix | 0xC)); // rotW = 0
    bw.Write((ushort) (prefix | 0xC)); // posX = 0
    bw.Write((ushort) (prefix | 0xC)); // posY = 0
    bw.Write((ushort) (prefix | 0xC)); // posZ = 0
    bw.Write((ushort) (prefix | 0xD)); // scaleX = 1
    bw.Write((ushort) (prefix | 0xD)); // scaleY = 1
    bw.Write((ushort) (prefix | 0xD)); // scaleZ = 1

    // Bone 1 (10 axes): rot = 0, posX = block of 2 overlapping FLOATS(3) chunks, rest singleton
    bw.Write((ushort) (prefix | 0xC)); // rotX
    bw.Write((ushort) (prefix | 0xC)); // rotY
    bw.Write((ushort) (prefix | 0xC)); // rotZ
    bw.Write((ushort) (prefix | 0xC)); // rotW

    // posX block: 2 keyframes with 2-byte byteSize placeholder
    var blockStart = bw.BaseStream.Position;
    bw.Write((ushort) ((2 << 4) | 5));
    bw.Write((ushort) 0);
    bw.Write((ushort) ((3 << 4) | 4)); // FLOATS len=3
    bw.Write(10f);
    bw.Write(11f);
    bw.Write(12f);
    bw.Write((ushort) ((3 << 4) | 4)); // FLOATS len=3 (overlapping frame 2)
    bw.Write(12f);
    bw.Write(13f);
    bw.Write(14f);
    var blockEnd = bw.BaseStream.Position;
    bw.BaseStream.Position = blockStart + 2;
    bw.Write((ushort) (blockEnd - blockStart));
    bw.BaseStream.Position = blockEnd;

    bw.Write((ushort) (prefix | 0xC)); // posY
    bw.Write((ushort) (prefix | 0xC)); // posZ
    bw.Write((ushort) (prefix | 0xD)); // scaleX
    bw.Write((ushort) (prefix | 0xD)); // scaleY
    bw.Write((ushort) (prefix | 0xD)); // scaleZ

    return ms.ToArray();
  }
}
