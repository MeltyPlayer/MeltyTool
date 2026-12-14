using System;
using System.Linq;
using System.Numerics;

using fin.math.matrix.four;
using fin.math.rotations;
using fin.model.impl;
using fin.model.skeleton;
using fin.model.skeleton.boneTransformViews;
using fin.ui;

using NUnit.Framework;

namespace fin.model.util;

[NonParallelizable]
public sealed class MeshExtensionsTests {
  [Test]
  [TestCase(0f, 0f)]
  [TestCase(90f, 0f)]
  [TestCase(180f, 0f)]
  [TestCase(-45f, 35f)]
  public void TestAddSimpleYawOnlyBillboardStandsUprightAndFacesCamera(
      float yawDegrees,
      float pitchDegrees) {
    var camera = new Camera {
        YawDegrees = yawDegrees,
        PitchDegrees = pitchDegrees,
    };

    var model = ModelImpl.CreateForViewer();
    var bone = model.Skeleton.Root;
    var skin = model.Skin;
    skin.AddMesh()
        .AddSimpleYawOnlyBillboard(bone, skin, 4f, 6f, alignBottom: true);

    var boneTransformManager = new BoneTransformManager();
    boneTransformManager.CalculateStaticMatricesForManualProjection(model, true);

    // Simulate SceneViewerGl (RotateX(+90)) + a rotated scene node.
    var modelMatrix =
        SystemMatrix4x4Util.FromTrs(
            new Vector3(10f, 20f, 30f),
            QuaternionUtil.CreateZyxRadians(0f, 0.7f, 0f),
            new Vector3(1f, 1f, 1f)) *
        Matrix4x4.CreateRotationX(90f * FinTrig.DEG_2_RAD);

    var boneTransformView = new SimpleBoneTransformView(model.Skeleton.Bones);
    boneTransformManager.CalculateMatrices(
        bone,
        skin.BoneWeights,
        boneTransformView,
        BoneWeightTransformType.FOR_RENDERING,
        modelMatrix);

    var worldMatrix =
        boneTransformManager.GetWorldMatrix(bone).Impl * modelMatrix;
    var vertices = skin.Vertices.ToArray();
    Assert.That(vertices, Has.Length.EqualTo(4));

    // ul, ur, lr, ll in world space
    var ul = Vector3.Transform(vertices[0].LocalPosition, worldMatrix);
    var ur = Vector3.Transform(vertices[1].LocalPosition, worldMatrix);
    var lr = Vector3.Transform(vertices[2].LocalPosition, worldMatrix);
    var ll = Vector3.Transform(vertices[3].LocalPosition, worldMatrix);

    // Top vertices sit at +6 world Z above bottom vertices, with zero tilt.
    var rightVec = ur - ul;
    var upVec = ul - ll;
    Assert.That(upVec.X, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(upVec.Y, Is.EqualTo(0f).Within(1e-4f));
    Assert.That(upVec.Z, Is.EqualTo(6f).Within(1e-4f));

    // Width vector matches camera right in XY plane (Normal x UnitZ).
    var expectedRight =
        Vector3.Normalize(
            Vector3.Cross(new Vector3(camera.Normal.X, camera.Normal.Y, 0),
                          Vector3.UnitZ));
    Assert.That(rightVec.X, Is.EqualTo(expectedRight.X * 4f).Within(1e-4f));
    Assert.That(rightVec.Y, Is.EqualTo(expectedRight.Y * 4f).Within(1e-4f));
    Assert.That(rightVec.Z, Is.EqualTo(0f).Within(1e-4f));

    // Bottom edge is centered on the world translation, unrotated sideways.
    var bottomCenter = (ll + lr) * 0.5f;
    var expectedTranslation =
        Vector3.Transform(new Vector3(10f, 20f, 30f),
                          Matrix4x4.CreateRotationX(90f * FinTrig.DEG_2_RAD));
    Assert.That(bottomCenter.X, Is.EqualTo(expectedTranslation.X).Within(1e-4f));
    Assert.That(bottomCenter.Y, Is.EqualTo(expectedTranslation.Y).Within(1e-4f));
    Assert.That(bottomCenter.Z, Is.EqualTo(expectedTranslation.Z).Within(1e-4f));
  }
}

