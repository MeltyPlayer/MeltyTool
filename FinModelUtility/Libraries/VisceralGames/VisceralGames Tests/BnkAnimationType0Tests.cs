using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.io;
using fin.model.impl;

using Assert = NUnit.Framework.Assert;

namespace visceral.api;

public sealed class BnkAnimationType0Tests {
  [Test]
  public void TestReadAnimationType0DecodesAllSections() {
    const uint rcbHash = 0x2b3d4c05;
    const ushort animLen = 3;
    const ushort boneCount = 4;

    // 4 active bones (bit 0 inactive, bits 1..4 active) out of 5 bones
    var rcbBytes = BuildMinimalRcb(rcbHash, bitMaskLength: 5, bitMask: [0b0001_1110]);
    var bnkBytes = BuildMinimalType0Bnk(rcbHash, boneCount, animLen);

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
          root.AddChild(0, 0, 0),
          root.AddChild(0, 0, 0),
          root.AddChild(0, 0, 0),
      };

      new BnkReader().ReadBnk(
          model,
          new FinFile(bnkPath),
          new FinFile(rcbPath),
          bones);

      Assert.That(model.AnimationManager.Animations, Has.Count.EqualTo(1));
      var anim = model.AnimationManager.Animations[0];
      Assert.That(anim.Name, Is.EqualTo("test_anim0"));
      Assert.That(anim.FrameCount, Is.EqualTo(3));
      Assert.That(anim.FrameRate, Is.EqualTo(30));

      // Bone 0 -> activeBones[0] == bones[1]: type 0x09 (static rot + 16-bit trans on X only)
      var track0 = anim.BoneTracks[bones[1]];
      var t0 = (ISeparateVector3Keyframes<Keyframe<float>>) track0.Translations!;
      Assert.That(t0.Axes[0].Definitions[0].ValueIn, Is.EqualTo(1.0f + 512f / 1024f).Within(1e-5f));
      Assert.That(t0.Axes[0].Definitions[1].ValueIn, Is.EqualTo(1.0f + 256f / 1024f).Within(1e-5f));
      Assert.That(t0.Axes[0].Definitions[2].ValueIn, Is.EqualTo(1.0f).Within(1e-5f));
      Assert.That(t0.Axes[1].Definitions[0].ValueIn, Is.EqualTo(2.0f).Within(1e-5f));

      // Bone 1 -> activeBones[1] == bones[2]: type 0x11 (static rot + 8-bit trans on Z only)
      var track1 = anim.BoneTracks[bones[2]];
      var t1 = (ISeparateVector3Keyframes<Keyframe<float>>) track1.Translations!;
      Assert.That(t1.Axes[2].Definitions[0].ValueIn, Is.EqualTo(-1.0f).Within(1e-5f));
      Assert.That(t1.Axes[2].Definitions[1].ValueIn, Is.EqualTo(-1.0f + 64f / 1024f).Within(1e-5f));
      Assert.That(t1.Axes[2].Definitions[2].ValueIn, Is.EqualTo(-1.0f + 128f / 1024f).Within(1e-5f));

      // Static rotation on bone 2 -> activeBones[2] == bones[3]: (-32768, 0, -32768) => (-PI, 0, -PI)
      var track2 = anim.BoneTracks[bones[3]];
      var r2 = (ISeparateEulerRadiansKeyframes<Keyframe<float>>) track2.Rotations!;
      var t2 = (ISeparateVector3Keyframes<Keyframe<float>>) track2.Translations!;
      Assert.That(r2.Axes[0].Definitions[0].ValueIn, Is.EqualTo(-MathF.PI).Within(1e-4f));
      Assert.That(t2.Axes[0].Definitions[0].ValueIn, Is.EqualTo(5.0f).Within(1e-5f));

      // Bone 3 -> activeBones[3] == bones[4]: type 0x02 (animated rot X via 00/-29, 01/+83, 11/0)
      var track3 = anim.BoneTracks[bones[4]];
      var r3 = (ISeparateEulerRadiansKeyframes<Keyframe<float>>) track3.Rotations!;
      Assert.That(r3.Axes[0].Definitions[0].ValueIn, Is.EqualTo(-29 * MathF.PI / 2048f).Within(1e-5f));
      Assert.That(r3.Axes[0].Definitions[1].ValueIn, Is.EqualTo(83 * MathF.PI / 2048f).Within(1e-5f));
      Assert.That(r3.Axes[0].Definitions[2].ValueIn, Is.EqualTo(0f).Within(1e-5f));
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
    bw.Write(1u);     // definitionsCount
    bw.Write(0x40u);  // definitionsOffset
    ms.Position = 0x40;
    bw.Write(defHash);
    bw.Write(0x48u);  // bitMaskOffsetOffset
    bw.Write(0x50u);  // bitMaskOffset
    bw.Write(bitMaskLength);
    bw.Write(bitMask);
    return ms.ToArray();
  }

  private static byte[] BuildMinimalType0Bnk(
      uint rcbHash,
      ushort boneCount,
      ushort animLen) {
    using var ms = new MemoryStream();
    using var bw = new BinaryWriter(ms);

    bw.Write(new byte[0x400]);

    // Header table at 0x24
    ms.Position = 0x24;
    bw.Write(1u);     // headerCount
    bw.Write(0x50u);  // headerOffsetTableOffset
    ms.Position = 0x50;
    bw.Write(0x60u);  // header[0]

    // AnimationHeader at 0x60 -> name at 0x70, root at 0x80
    ms.Position = 0x60;
    bw.Write(0x70u);
    bw.Write(0x80u);
    ms.Position = 0x70;
    bw.Write("test_anim0\0"u8);

    // MaybeBone ROOT (0x02) at 0x80 -> child 0x90
    ms.Position = 0x80;
    bw.Write((byte) 0x02);
    bw.Write((byte) 1);
    bw.Write((byte) 0);
    bw.Write((byte) 0);
    bw.Write(0u);
    bw.Write(0u);
    bw.Write(0x90u);

    // MaybeBone ANIMATED (0x16) at 0x90 -> AnimationData at 0x100
    ms.Position = 0x90;
    bw.Write((byte) 0x16);
    bw.Write((byte) 0);
    bw.Write((byte) 1);
    bw.Write((byte) 0);
    bw.Write(0u);
    bw.Write(0u);
    bw.Write(0x100u);

    // AnimationData0 at 0x100
    const uint animData = 0x100;
    ms.Position = animData + 0x14;
    bw.Write(rcbHash);
    bw.Write((uint) animLen);
    ms.Position = animData + 0x20;
    bw.Write((ushort) 0); // animationType = 0

    ms.Position = animData + 0x48;
    bw.Write(boneCount);
    bw.Write((ushort) 0x10);
    ms.Position = animData + 0x54;
    bw.Write(animLen);
    bw.Write((ushort) (animLen * 2));
    bw.Write((ushort) 30);   // frameRate
    bw.Write((ushort) 1);    // type2BoneCount (bone 3)
    bw.Write((ushort) 3);    // type1BoneCount (bones 0, 1, 2)
    bw.Write((ushort) 0);
    bw.Write((ushort) 0);
    bw.Write((ushort) 1);    // type8BoneCount (bone 0)
    bw.Write((ushort) 1);    // type16BoneCount (bone 1)
    bw.Write((ushort) 1);    // stride16
    bw.Write((ushort) 1);    // stride8

    // Relative section offsets (relative to sec[0] = 0x100 + 0xb0 = 0x1b0)
    const uint secBase = animData + 0xb0;
    const uint offSec0 = 0x00;  // boneTypes (4 bytes)
    const uint offSec9 = 0x10;  // type2 mask
    const uint offSec10 = 0x18; // type8 mask
    const uint offSec11 = 0x20; // type16 mask
    const uint offSec2 = 0x28;  // type1 static rot (3 * 6 = 18 bytes)
    const uint offSec1 = 0x40;  // type2 base rot (1 * 6 = 6 bytes)
    const uint offSec4 = 0x50;  // static trans (bones 2, 3 = 2 * 12 = 24 bytes)
    const uint offSec7 = 0x70;  // type8 base trans (12 bytes)
    const uint offSec8 = 0x80;  // type16 base trans (12 bytes)
    const uint offSec5 = 0x90;  // 16b trans deltas (3 * 2 = 6 bytes)
    const uint offSec6 = 0x98;  // 8b trans deltas (3 * 1 = 3 bytes)
    const uint offSec13 = 0xa0; // frame offsets (3 * 2 = 6 bytes)
    const uint offSec12 = 0xa8; // rotation bitstream

    uint[] relPtrs = [
        1000u + offSec0,  // 0
        1000u + offSec1,  // 1
        1000u + offSec2,  // 2
        0u,               // 3
        1000u + offSec4,  // 4
        1000u + offSec5,  // 5
        1000u + offSec6,  // 6
        1000u + offSec7,  // 7
        1000u + offSec8,  // 8
        1000u + offSec9,  // 9
        1000u + offSec10, // 10
        1000u + offSec11, // 11
        1000u + offSec12, // 12
        1000u + offSec13, // 13
    ];
    ms.Position = animData + 0x78;
    foreach (var p in relPtrs) {
      bw.Write(p);
    }

    // sec[0]: boneTypes = [0x09, 0x11, 0x01, 0x02]
    ms.Position = secBase + offSec0;
    bw.Write(new byte[] { 0x09, 0x11, 0x01, 0x02 });

    ms.Position = secBase + offSec9;
    bw.Write(0x1UL); // type2 bone 3: component X (bit 0)

    ms.Position = secBase + offSec10;
    bw.Write(0x3UL); // type8 bone 0: code 3 => X only

    ms.Position = secBase + offSec11;
    bw.Write(0x1UL); // type16 bone 1: code 1 => Z only

    // sec[2]: static rot for bones 0, 1, 2
    ms.Position = secBase + offSec2;
    foreach (var v in new short[] { 0, 0, 0, 0, 0, 0, -32768, 0, -32768 }) {
      bw.Write(v);
    }

    // sec[1]: base rot for bone 3
    ms.Position = secBase + offSec1;
    foreach (var v in new short[] { 0, 0, 0 }) {
      bw.Write(v);
    }

    // sec[4]: static trans for bones 2, 3
    ms.Position = secBase + offSec4;
    bw.Write(5.0f); bw.Write(0.0f); bw.Write(0.0f);
    bw.Write(0.0f); bw.Write(0.0f); bw.Write(0.0f);

    // sec[7]: base trans for bone 0 (type8)
    ms.Position = secBase + offSec7;
    bw.Write(1.0f); bw.Write(2.0f); bw.Write(3.0f);

    // sec[8]: base trans for bone 1 (type16)
    ms.Position = secBase + offSec8;
    bw.Write(0.0f); bw.Write(0.0f); bw.Write(-1.0f);

    // sec[5]: 16-bit deltas for bone 0 X
    ms.Position = secBase + offSec5;
    bw.Write((ushort) 512);
    bw.Write((ushort) 256);
    bw.Write((ushort) 0);

    // sec[6]: 8-bit deltas for bone 1 Z
    ms.Position = secBase + offSec6;
    bw.Write(new byte[] { 0, 64, 128 });

    // sec[13]: frame offsets into sec[12] (2B, 2B, 1B)
    ms.Position = secBase + offSec13;
    bw.Write((ushort) 0);
    bw.Write((ushort) 2);
    bw.Write((ushort) 4);

    // sec[12]: 0x3f8c => -29 (12-bit), 0x54c0 => 83 (8-bit), 0xc0 => 0
    ms.Position = secBase + offSec12;
    bw.Write(new byte[] { 0x3f, 0x8c, 0x54, 0xc0, 0xc0 });

    return ms.ToArray();
  }
}
