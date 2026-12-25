using System.Numerics;

using f3dzex2.image;
using f3dzex2.io;

using fin.math.rotations;
using fin.model;
using fin.model.impl;
using fin.model.skeleton;
using fin.model.util;
using fin.schema.vector;
using fin.ui;
using fin.util.enumerables;

using NUnit.Framework;

using schema.binary;

using sm64.api;
using sm64.LevelInfo;
using sm64.memory;
using sm64.schema;
using sm64.scripts;
using sm64.Scripts;
using sm64.scripts.geo;

using Assert = NUnit.Framework.Assert;

namespace sm64;

public sealed class Sm64TransformTests {
  private sealed class TestGeoCommandList(IReadOnlyList<IGeoCommand> commands)
      : IGeoCommandList {
    public IReadOnlyList<IGeoCommand> Commands => commands;
  }

  [Test]
  public void TestCreateZxyRotationMatrixMatchesSm64Order() {
    var rotMatrix = Sm64TransformUtil.CreateZxyRotationMatrix(45, 180, 180);
    var rotated = Vector3.Transform(new Vector3(0, -400, 947), rotMatrix);

    Assert.That(rotated.X, Is.EqualTo(0f).Within(1e-3f));
    Assert.That(rotated.Y, Is.EqualTo(-386.787f).Within(1e-2f));
    Assert.That(rotated.Z, Is.EqualTo(-952.473f).Within(1e-2f));
  }

  [Test]
  public void TestCreateTranslationAndRotationMatrixRotatesBeforeTranslating() {
    var geoScripts = new GeoScriptsV2();
    var matrix = geoScripts.CreateTranslationAndRotationMatrix_(
        new Vector3s { X = 10, Y = 0, Z = 0 },
        new Vector3s { X = 0, Y = 90, Z = 0 });

    var transformed = Vector3.Transform(new Vector3(1, 0, 0), matrix.Impl);

    Assert.That(transformed.X, Is.EqualTo(10f).Within(1e-4f));
    Assert.That(transformed.Y, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(transformed.Z, Is.EqualTo(-1f).Within(1e-4f));
  }

  [Test]
  public void TestGeoScriptsIsolateSiblingsAndScaleChildrenInParentSpace() {
    var hardware = new N64Hardware<ISm64Memory> {
        Memory = new Sm64Memory(),
        Rsp = new Rsp(),
    };
    var mdlLods = new Model3DLods(hardware);

    var scaleCmd = new GeoScaleCommand { Scale = 16384 }; // 0.25x
    var sibling1 = new GeoAnimatedPartCommand();
    sibling1.Translation.X = 400;
    var sibling2 = new GeoAnimatedPartCommand();
    sibling2.Translation.Y = 200;

    var commandList = new TestGeoCommandList([
        scaleCmd,
        new GeoOpenNodeCommand(),
        sibling1,
        new GeoOpenNodeCommand(),
        new GeoCloseNodeCommand(),
        // Re-open immediately after CloseNode (mirrors Bob-omb GeoScript pattern)
        new GeoOpenNodeCommand(),
        sibling2,
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
    ]);

    var root = new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY);
    new GeoScriptsV2().Add(mdlLods, null!, commandList, root);

    Assert.That(mdlLods.Node, Is.Not.Null);
    var sibling2Pos = Vector3.Transform(Vector3.Zero, mdlLods.Node!.matrix.Impl);
    Assert.That(sibling2Pos.X, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(sibling2Pos.Y, Is.EqualTo(50f).Within(1e-4f));
    Assert.That(sibling2Pos.Z, Is.EqualTo(0f).Within(1e-4f));
  }

  [Test]
  public void TestBillboardPreAdjustmentFacesCameraRightSideUp() {
    _ = new Camera { YawDegrees = 0, PitchDegrees = 0 };
    var model = ModelImpl.CreateForViewer();
    model.Skeleton.Root.AlwaysFaceTowardsCamera(
        FaceTowardsCameraType.YAW_ONLY,
        QuaternionUtil.CreateZyxRadians(-MathF.PI / 2, 0, 0));

    Assert.That(model.Skeleton.Root.TryGetFaceCameraQuaternion(out var q), Is.True);
    var m = Matrix4x4.CreateFromQuaternion(q);

    var right = Vector3.Transform(Vector3.UnitX, m);
    var up = Vector3.Transform(Vector3.UnitY, m);
    var forward = Vector3.Transform(Vector3.UnitZ, m);

    Assert.That(right.X, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(right.Y, Is.EqualTo(-1f).Within(1e-4f));
    Assert.That(right.Z, Is.EqualTo(0f).Within(1e-4f));

    Assert.That(up.X, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(up.Y, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(up.Z, Is.EqualTo(1f).Within(1e-4f));

    Assert.That(forward.X, Is.EqualTo(-1f).Within(1e-4f));
    Assert.That(forward.Y, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(forward.Z, Is.EqualTo(0f).Within(1e-4f));
  }

  [Test]
  [TestCase(0, 90, 0)]
  [TestCase(0, -90, 0)]
  [TestCase(30, 90, 45)]
  [TestCase(-40, -90, 120)]
  [TestCase(90, 90, 180)]
  public void TestQuaternionUtilToEulerGimbalLockRoundtrip(
      float xDeg,
      float yDeg,
      float zDeg) {
    var degToRad = MathF.PI / 180f;
    var expected = QuaternionUtil.CreateZyxRadians(
        xDeg * degToRad, yDeg * degToRad, zDeg * degToRad);

    var euler = QuaternionUtil.ToEulerRadians(expected);
    var actual = QuaternionUtil.CreateZyxRadians(euler.X, euler.Y, euler.Z);

    var dot = MathF.Abs(Quaternion.Dot(
        Quaternion.Normalize(expected),
        Quaternion.Normalize(actual)));
    Assert.That(dot, Is.EqualTo(1f).Within(1e-5f));
  }

  [Test]
  public void TestGeoSwitchSiblingsShareBoneIndexWhenPosing() {
    var hardware = new N64Hardware<ISm64Memory>();
    var mdlLods = new Model3DLods(hardware);

    var anim0 = new GeoAnimatedPartCommand();
    var animSwitchCase0 = new GeoAnimatedPartCommand();
    animSwitchCase0.Translation.X = 10;
    var animSwitchCase1 = new GeoAnimatedPartCommand();
    animSwitchCase1.Translation.X = 10;
    var animAfterSwitch = new GeoAnimatedPartCommand();
    animAfterSwitch.Translation.X = 20;

    var commandList = new TestGeoCommandList([
        anim0,
        new GeoOpenNodeCommand(),
        new GeoSwitchCommand(),
        new GeoOpenNodeCommand(),
        animSwitchCase0,
        animSwitchCase1,
        new GeoCloseNodeCommand(),
        animAfterSwitch,
        new GeoCloseNodeCommand(),
    ]);

    var idlePose = new Sm64IdlePose(
        new Vector3(0, 100, 0),
        [
            new Vector3(0, 0, 90),  // bone 0: rotates +X -> +Y
            new Vector3(0, 0, 0),   // bone 1 (switch siblings): should NOT consume bone 2
            new Vector3(0, 0, 0),   // bone 2 (post-switch)
        ]);

    var root = new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY);
    new GeoScriptsV2().Add(mdlLods, null!, commandList, root, idlePose);

    Assert.That(mdlLods.AnimatedPartCount, Is.EqualTo(3));
    Assert.That(mdlLods.Node, Is.Not.Null);
    var postSwitchPos = Vector3.Transform(Vector3.Zero, mdlLods.Node!.matrix.Impl);
    Assert.That(postSwitchPos.X, Is.EqualTo(0f).Within(1e-3f));
    Assert.That(postSwitchPos.Y, Is.EqualTo(120f).Within(1e-3f));
    Assert.That(postSwitchPos.Z, Is.EqualTo(0f).Within(1e-3f));
  }

  private sealed class StubSm64Memory(IReadOnlyDictionary<uint, byte[]> displayLists)
      : ISm64Memory {
    public byte? AreaId { get; set; }
    public Endianness Endianness => SchemaConstants.SM64_ENDIANNESS;

    public bool IsValidSegment(uint segmentIndex) => true;

    public bool IsValidSegmentedAddress(uint segmentedAddress)
      => displayLists.ContainsKey(segmentedAddress);

    public SchemaBinaryReader OpenAtSegmentedAddress(uint segmentedAddress)
      => new(displayLists[segmentedAddress], this.Endianness);

    public bool TryOpenReaderAt(uint segmentedAddress, out IBinaryReader? reader) {
      if (displayLists.TryGetValue(segmentedAddress, out var bytes)) {
        reader = new SchemaBinaryReader(bytes, this.Endianness);
        return true;
      }

      reader = null;
      return false;
    }

    public IEnumerable<SchemaBinaryReader> OpenPossibilitiesAtSegmentedAddress(
        uint address)
      => this.OpenAtSegmentedAddress(address).Yield();

    public bool TryToOpenPossibilitiesAtSegmentedAddress(
        uint segmentedAddress,
        out IEnumerable<SchemaBinaryReader> possibilities) {
      if (displayLists.TryGetValue(segmentedAddress, out var bytes)) {
        possibilities = new SchemaBinaryReader(bytes, this.Endianness).Yield();
        return true;
      }

      possibilities = [];
      return false;
    }

    public SchemaBinaryReader OpenSegment(
        ISegmentChunk segmentChunk,
        uint? offset = null)
      => throw new NotImplementedException();

    public IEnumerable<SchemaBinaryReader> OpenPossibilitiesForSegment(
        uint segmentIndex)
      => throw new NotImplementedException();

    public void AddSegment(uint segmentIndex, ISegmentChunk segment)
      => throw new NotImplementedException();

    public void SetSegment(uint segmentIndex, ISegmentChunk segment)
      => throw new NotImplementedException();

    public SchemaBinaryReader OpenSegment(uint segmentIndex)
      => throw new NotImplementedException();

    public ISegmentChunk GetSegment(uint segmentIndex)
      => throw new NotImplementedException();

    public bool IsSegmentCompressed(uint segmentIndex) => false;
  }

  private static byte[] CreateMinimalTriangleDisplayList(uint vtxSegAddr) {
    // F3D: G_VTX (4 verts, 0x40 bytes), G_TRI1 (0, 1, 2 -> 0x00, 0x0A, 0x14), G_ENDDL
    var dlBytes = new List<byte>();
    void EmitCmd(uint w0, uint w1) {
      dlBytes.Add((byte) (w0 >> 24));
      dlBytes.Add((byte) ((w0 >> 16) & 0xFF));
      dlBytes.Add((byte) ((w0 >> 8) & 0xFF));
      dlBytes.Add((byte) (w0 & 0xFF));
      dlBytes.Add((byte) (w1 >> 24));
      dlBytes.Add((byte) ((w1 >> 16) & 0xFF));
      dlBytes.Add((byte) ((w1 >> 8) & 0xFF));
      dlBytes.Add((byte) (w1 & 0xFF));
    }

    EmitCmd(0x04300040u, vtxSegAddr);
    EmitCmd(0xBF000000u, 0x00000A14u);
    EmitCmd(0xB8000000u, 0x00000000u);
    return [.. dlBytes];
  }

  private static byte[] CreateDummyVerticesBytes() => new byte[64];

  [Test]
  public void TestAnimatedPartDisplayListBindsToItsOwnBone() {
    const uint vtxAddr = 0x07000000u;
    const uint dlAddr = 0x07001000u;
    var hardware = new N64Hardware<ISm64Memory> {
        Memory = new StubSm64Memory(new Dictionary<uint, byte[]> {
            [vtxAddr] = CreateDummyVerticesBytes(),
            [dlAddr] = CreateMinimalTriangleDisplayList(vtxAddr),
        }),
        Rsp = new Rsp(),
    };
    hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };

    var mdlLods = new Model3DLods(hardware) {
        BuildSkeletonForAnimatedParts = true,
    };
    var part = new GeoAnimatedPartCommand {
        DisplayListSegmentedAddress = dlAddr,
    };
    part.Translation.X = 10;
    var script = new TestGeoCommandList([part]);
    new GeoScriptsV2().Add(
        mdlLods,
        null!,
        script,
        new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY));

    var animatedBone = mdlLods.AnimatedBones[0];
    var vertices = mdlLods.HighestLod2.Model.Skin.Meshes
                       .SelectMany(mesh => mesh.Primitives)
                       .SelectMany(primitive => primitive.Vertices);
    Assert.That(vertices, Is.Not.Empty);
    Assert.That(vertices.All(vertex =>
                    ReferenceEquals(vertex.BoneWeights?.Weights.Single().Bone,
                                    animatedBone)),
                Is.True);
  }

  [Test]
  public void TestAddDlPreservesZModeDecForBlending2() {
    var hardware = new N64Hardware<ISm64Memory> {
        Memory = new StubSm64Memory(new Dictionary<uint, byte[]> {
            [0x07000000u] = CreateDummyVerticesBytes(),
            [0x07001000u] = CreateMinimalTriangleDisplayList(0x07000000u),
        }),
        Rsp = new Rsp(),
    };
    hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };

    var mdlLods = new Model3DLods(hardware) { IsAreaModel = true };
    mdlLods.AddDl(0x07001000u, GeoDrawingLayer.BLENDING2);

    var mat = mdlLods.HighestLod2.Model.MaterialManager.All.Single();
    Assert.That(mat.IsDecal, Is.True);
  }

  [Test]
  public void TestGeoSwitchDeduplicatesAreaDisplayListsAndTakesFirstNonAreaCase() {
    const uint vtxAddr = 0x07000000u;
    const uint dlRoom0 = 0x07001000u;
    const uint dlRoom1 = 0x07002000u;
    var memory = new StubSm64Memory(new Dictionary<uint, byte[]> {
        [vtxAddr] = CreateDummyVerticesBytes(),
        [dlRoom0] = CreateMinimalTriangleDisplayList(vtxAddr),
        [dlRoom1] = CreateMinimalTriangleDisplayList(vtxAddr),
    });

    // Pattern like BBH geo_switch_area: case 0 (room0), case 1 (room1), case 2 (room0 + room1).
    var areaScript = new TestGeoCommandList([
        new GeoSwitchCommand(),
        new GeoOpenNodeCommand(),
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.BLENDING1,
            DisplayListSegmentedAddress = dlRoom0,
        },
        new GeoCloseNodeCommand(),
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.BLENDING1,
            DisplayListSegmentedAddress = dlRoom1,
        },
        new GeoCloseNodeCommand(),
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.BLENDING1,
            DisplayListSegmentedAddress = dlRoom0,
        },
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.BLENDING1,
            DisplayListSegmentedAddress = dlRoom1,
        },
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
    ]);

    var areaHardware = new N64Hardware<ISm64Memory> {
        Memory = memory,
        Rsp = new Rsp(),
    };
    areaHardware.Rdp = new Rdp { Tmem = new NoclipTmem(areaHardware) };
    var areaMdl = new Model3DLods(areaHardware) { IsAreaModel = true };
    new GeoScriptsV2().Add(
        areaMdl,
        null!,
        areaScript,
        new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY));
    Assert.That(areaMdl.HighestLod2.GetNumberOfTriangles(), Is.EqualTo(2));

    // Non-area switch (e.g. multi-frame flame sprite): only emit case 0.
    var objScript = new TestGeoCommandList([
        new GeoSwitchCommand(),
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.BLENDING1,
            DisplayListSegmentedAddress = dlRoom0,
        },
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.BLENDING1,
            DisplayListSegmentedAddress = dlRoom1,
        },
        new GeoCloseNodeCommand(),
    ]);

    var objHardware = new N64Hardware<ISm64Memory> {
        Memory = memory,
        Rsp = new Rsp(),
    };
    objHardware.Rdp = new Rdp { Tmem = new NoclipTmem(objHardware) };
    var objMdl = new Model3DLods(objHardware);
    new GeoScriptsV2().Add(
        objMdl,
        null!,
        objScript,
        new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY));
    Assert.That(objMdl.HighestLod2.GetNumberOfTriangles(), Is.EqualTo(1));
  }

  private static byte[] CreateVerticesBytes((short x, short y, short z) v0) {
    var bytes = new byte[64];
    bytes[0] = (byte) (v0.x >> 8);
    bytes[1] = (byte) (v0.x & 0xFF);
    bytes[2] = (byte) (v0.y >> 8);
    bytes[3] = (byte) (v0.y & 0xFF);
    bytes[4] = (byte) (v0.z >> 8);
    bytes[5] = (byte) (v0.z & 0xFF);
    return bytes;
  }

  [Test]
  public void TestConfigureBillboardSkinsUnboundVerticesToRoot() {
    var model = ModelImpl.CreateForViewer();
    var v0 = model.Skin.AddVertex(new Vector3(-10, 0, 0));
    var v1 = model.Skin.AddVertex(new Vector3(10, 0, 0));
    var v2 = model.Skin.AddVertex(new Vector3(0, 20, 0));
    model.Skin.AddMesh().AddTriangles(v0, v1, v2);

    Sm64LevelSceneImporter.ConfigureBillboard(model);

    Assert.That(
        model.Skeleton.Root.FaceTowardsCameraType,
        Is.EqualTo(FaceTowardsCameraType.YAW_ONLY));
    Assert.That(model.Skin.BoneWeights.Count, Is.EqualTo(1));
    Assert.That(v0.BoneWeights, Is.Not.Null);
    Assert.That(v1.BoneWeights, Is.Not.Null);
    Assert.That(v2.BoneWeights, Is.Not.Null);
    Assert.That(v0.BoneWeights!.VertexSpace, Is.EqualTo(VertexSpace.RELATIVE_TO_BONE));
  }

  [Test]
  public void TestGeoBillboardResetsAncestorScaleAndBindsOnlyBillboardSubtree() {
    const uint vtxAddr = 0x07000000u;
    const uint dlSpikes = 0x07001000u;
    const uint dlBody = 0x07002000u;
    const uint dlChildScaled = 0x07003000u;
    var memory = new StubSm64Memory(new Dictionary<uint, byte[]> {
        [vtxAddr] = CreateVerticesBytes((100, 0, 0)),
        [dlSpikes] = CreateMinimalTriangleDisplayList(vtxAddr),
        [dlBody] = CreateMinimalTriangleDisplayList(vtxAddr),
        [dlChildScaled] = CreateMinimalTriangleDisplayList(vtxAddr),
    });

    var script = new TestGeoCommandList([
        new GeoScaleCommand { Scale = 3u * 65536u },
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.OPAQUE_WITH_AA,
            DisplayListSegmentedAddress = dlSpikes,
        },
        new GeoTranslationCommand {
            Translation = { X = 10, Y = 0, Z = 0 },
        },
        new GeoOpenNodeCommand(),
        new GeoBillboardCommand {
            Translation = { X = 5, Y = 0, Z = 0 },
        },
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.TRANSPARENT_PIXELS,
            DisplayListSegmentedAddress = dlBody,
        },
        new GeoScaleCommand { Scale = 32768u },
        new GeoOpenNodeCommand(),
        new GeoDisplayListCommand {
            DrawingLayer = GeoDrawingLayer.TRANSPARENT_PIXELS,
            DisplayListSegmentedAddress = dlChildScaled,
        },
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
    ]);

    var hardware = new N64Hardware<ISm64Memory> {
        Memory = memory,
        Rsp = new Rsp(),
    };
    hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };
    var mdlLods = new Model3DLods(hardware);
    new GeoScriptsV2().Add(
        mdlLods,
        null!,
        script,
        new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY));

    var model = mdlLods.HighestLod2.Model;
    var billboardBone = model.Skeleton.Root.Children.Single();
    Assert.That(billboardBone.FaceTowardsCameraType,
                Is.EqualTo(FaceTowardsCameraType.YAW_AND_PITCH));
    Assert.That(billboardBone.Transform.LocalMatrix.Translation,
                Is.EqualTo(new Vector3(45, 0, 0)));

    var primitives = model.Skin.Meshes.SelectMany(m => m.Primitives).ToArray();
    Assert.That(primitives.Length, Is.EqualTo(3));

    // Sibling spikes keep ancestor 3.0 scale and remain unbound.
    var spikeVert0 = primitives[0].Vertices[0];
    Assert.That(spikeVert0.LocalPosition, Is.EqualTo(new Vector3(300, 0, 0)));
    Assert.That(spikeVert0.BoneWeights, Is.Null);

    // Billboard vertices stay relative to billboardBone so the bone transform
    // does not apply the worldPos (45,0,0) offset twice.
    var bodyVert0 = primitives[1].Vertices[0];
    Assert.That(bodyVert0.LocalPosition, Is.EqualTo(new Vector3(100, 0, 0)));
    Assert.That(bodyVert0.BoneWeights?.Weights[0].Bone, Is.SameAs(billboardBone));
    Assert.That(bodyVert0.BoneWeights?.VertexSpace,
                Is.EqualTo(VertexSpace.RELATIVE_TO_BONE));

    // Child scale 0.5 inside GeoBillboardCommand still applies -> (50, 0, 0) local.
    var childScaledVert0 = primitives[2].Vertices[0];
    Assert.That(childScaledVert0.LocalPosition, Is.EqualTo(new Vector3(50, 0, 0)));
    Assert.That(childScaledVert0.BoneWeights?.Weights[0].Bone,
                Is.SameAs(billboardBone));

    var boneTransformManager = new BoneTransformManager();
    boneTransformManager.CalculateStaticMatricesForManualProjection(model, true);
    boneTransformManager.ProjectVertexPosition(spikeVert0, out var spikeWorld);
    boneTransformManager.ProjectVertexPosition(bodyVert0, out var bodyWorld);
    boneTransformManager.ProjectVertexPosition(childScaledVert0, out var childWorld);

    Assert.That(spikeWorld, Is.EqualTo(new Vector3(300, 0, 0)));
    Assert.That(bodyWorld, Is.EqualTo(new Vector3(145, 0, 0)));
    Assert.That(childWorld, Is.EqualTo(new Vector3(95, 0, 0)));
  }

  [Test]
  public void TestAnimatedPartVerticesAreNotDoubleTransformed() {
    const uint vtxAddr0 = 0x07000000u;
    const uint vtxAddr1 = 0x07000100u;
    const uint dl0 = 0x07001000u;
    const uint dl1 = 0x07002000u;
    var memory = new StubSm64Memory(new Dictionary<uint, byte[]> {
        [vtxAddr0] = CreateVerticesBytes((20, 0, 0)),
        [vtxAddr1] = CreateVerticesBytes((12, 8, 0)),
        [dl0] = CreateMinimalTriangleDisplayList(vtxAddr0),
        [dl1] = CreateMinimalTriangleDisplayList(vtxAddr1),
    });

    var part0 = new GeoAnimatedPartCommand {
        DisplayListSegmentedAddress = dl0,
    };
    part0.Translation.Y = 100;
    var part1 = new GeoAnimatedPartCommand {
        DisplayListSegmentedAddress = dl1,
    };
    part1.Translation.X = 40;

    var script = new TestGeoCommandList([
        new GeoScaleCommand { Scale = 16384u }, // 0.25x
        new GeoOpenNodeCommand(),
        part0,
        new GeoOpenNodeCommand(),
        part1,
        new GeoCloseNodeCommand(),
        new GeoCloseNodeCommand(),
    ]);

    var hardware = new N64Hardware<ISm64Memory> {
        Memory = memory,
        Rsp = new Rsp(),
    };
    hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };
    var mdlLods = new Model3DLods(hardware) {
        BuildSkeletonForAnimatedParts = true,
    };
    new GeoScriptsV2().Add(
        mdlLods,
        null!,
        script,
        new GeoScriptNode(null, fin.math.matrix.four.FinMatrix4x4.IDENTITY));

    var model = mdlLods.HighestLod2.Model;
    var primitives = model.Skin.Meshes.SelectMany(m => m.Primitives).ToArray();
    Assert.That(primitives.Length, Is.EqualTo(2));

    var vert0 = primitives[0].Vertices[0];
    var vert1 = primitives[1].Vertices[0];
    Assert.That(vert0.LocalPosition, Is.EqualTo(new Vector3(20, 0, 0)));
    Assert.That(vert1.LocalPosition, Is.EqualTo(new Vector3(12, 8, 0)));

    var boneTransformManager = new BoneTransformManager();
    boneTransformManager.CalculateStaticMatricesForManualProjection(model, true);
    boneTransformManager.ProjectVertexPosition(vert0, out var world0);
    boneTransformManager.ProjectVertexPosition(vert1, out var world1);

    Assert.That(world0, Is.EqualTo(new Vector3(5, 25, 0)));
    Assert.That(world1, Is.EqualTo(new Vector3(13, 27, 0)));
  }
}
