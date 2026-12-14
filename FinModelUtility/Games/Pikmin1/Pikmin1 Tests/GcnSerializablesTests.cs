using System.Numerics;

using fin.schema.vector;

using NUnit.Framework;

using pikmin1.schema.mod;
using pikmin1.schema.mod.collision;

using schema.binary;
using schema.binary.testing;

namespace pikmin1.schema;

using Plane = mod.collision.Plane;

public sealed class GcnSerializablesTests {
  private static readonly byte[] SEQ_BYTES_
      = Enumerable.Range(0, 100).Select(i => (byte) i).ToArray();

  [Test]
  public Task TestBaseCollTriInfo()
    => TestGcnSerializableSimple_(new BaseCollTriInfo());

  [Test]
  public Task TestBaseRoomInfo()
    => TestGcnSerializableSimple_(new BaseRoomInfo());

  [Test]
  public Task TestCollGroup() {
    var collGroup = new CollGroup();
    collGroup.unknown1 = [1, 2, 3, 4];

    return TestGcnSerializableExisting_(collGroup);
  }

  [Test]
  public Task TestCollGrid() {
    var collGrid = new CollGrid();

    collGrid.boundsMin = new Vector3(1, 2, 3);
    collGrid.boundsMax = new Vector3(4, 5, 6);
    collGrid.unknown1 = 7;
    collGrid.gridX = 2;
    collGrid.gridY = 3;
    for (var i = 0; i < 2 * 3; ++i) {
      collGrid.unknown2.Add(i);
    }

    var collGroup = new CollGroup();
    collGroup.unknown1 = [1, 2, 3, 4];

    collGrid.groups.Add(collGroup);
    collGrid.groups.Add(collGroup);

    return TestGcnSerializableExisting_(collGrid);
  }

  /*[Test]
  public Task TestEnvelope() => TestGcnSerializableSimple_(new Envelope());*/

  [Test]
  public Task TestJoint() {
    var joint = new Joint();

    joint.parentIdx = 1;
    joint.flags = 2;
    joint.boundsMin = new Vector3(3.1f, 4.1f, 5.1f);
    joint.boundsMax = new Vector3(6.1f, 7.1f, 8.1f);
    joint.volumeRadius = 9.1f;
    joint.scale = new Vector3(10.1f, 11.1f, 12.1f);
    joint.rotation = new Vector3(13.1f, 14.1f, 15.1f);
    joint.position = new Vector3(16.1f, 17.1f, 18.1f);
    joint.matpolys = [
        new JointMatPoly {
            matIdx = 19,
            meshIdx = 20,
        },
        new JointMatPoly {
            matIdx = 20,
            meshIdx = 21,
        }
    ];

    return TestGcnSerializableExisting_(joint);
  }

  [Test]
  public Task TestJointMatPoly()
    => TestGcnSerializableSimple_(new JointMatPoly());

  [Test]
  public Task TestNbt() => TestGcnSerializableSimple_(new Nbt());

  [Test]
  public Task TestPlane() => TestGcnSerializableSimple_(new Plane());

  [Test]
  public Task TestTexture() {
    var texture = new Texture {
        width = 1,
        height = 2,
        format = (Texture.TextureFormat) 3,
    };
    texture.imageData = [5, 6];

    return TestGcnSerializableExisting_(texture);
  }

  [Test]
  public Task TestTextureAttributes() {
    var textureAttributes = new TextureAttributes {
        TextureImageIndex = 1,
        WrapFlags = 2,
        Unk1 = 3,
        WidthPercent = 123f
    };

    return TestGcnSerializableExisting_(textureAttributes);
  }

  [Test]
  public Task TestVector2i() => TestGcnSerializableSimple_(new Vector2i());

  [Test]
  public Task TestVector3i() => TestGcnSerializableSimple_(new Vector3i());

  [Test]
  public Task TestVtxMatrix() => TestGcnSerializableSimple_(new VtxMatrix());

  private static async Task TestGcnSerializableSimple_(
      IBinaryConvertible gcnSerializable) {
    using var reader = new SchemaBinaryReader(SEQ_BYTES_, Endianness.BigEndian);
    await BinarySchemaAssert.ReadsAndWritesIdentically(reader, gcnSerializable);
  }

  private static Task TestGcnSerializableExisting_(
      IBinaryConvertible gcnSerializable)
    => BinarySchemaAssert.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        gcnSerializable);
}