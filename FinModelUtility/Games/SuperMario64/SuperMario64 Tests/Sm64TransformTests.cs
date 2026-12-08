using System.Numerics;

using f3dzex2.image;

using fin.math.rotations;
using fin.model;
using fin.model.impl;
using fin.model.util;
using fin.schema.vector;
using fin.ui;

using NUnit.Framework;

using sm64.LevelInfo;
using sm64.memory;
using sm64.scripts;
using sm64.Scripts;
using sm64.scripts.geo;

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
}
