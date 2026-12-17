using System.Drawing;
using System.Numerics;

using fin.math.matrix.four;
using fin.ui.rendering.gl;

using NUnit.Framework;

namespace fin.model.impl;

public sealed class BoneWeightsAndVertexTests {
  [Test]
  public void TestBoneWeightsDictionaryEqualsAndVertexSpaceCache() {
    var model = ModelImpl.CreateForViewer();
    var bone = model.Skeleton.Root.AddChild(1, 2, 3);

    var dict = new BoneWeightsDictionary();
    var wNull1 = dict.GetOrCreate(
        VertexSpace.RELATIVE_TO_WORLD,
        out var createdNull1,
        new BoneWeight(bone, null, 1));
    var wNull2 = dict.GetOrCreate(
        VertexSpace.RELATIVE_TO_WORLD,
        out var createdNull2,
        new BoneWeight(bone, null, 1));

    Assert.That(createdNull1, Is.True);
    Assert.That(createdNull2, Is.False);
    Assert.That(wNull2, Is.SameAs(wNull1));
    Assert.That(wNull1.Equals(wNull2), Is.True);

    var inv = FinMatrix4x4.IDENTITY.CloneAndInvert();
    var wMat1 = dict.GetOrCreate(
        VertexSpace.RELATIVE_TO_BONE,
        out var createdMat1,
        new BoneWeight(bone, inv, 1));
    var wMat2 = dict.GetOrCreate(
        VertexSpace.RELATIVE_TO_BONE,
        out var createdMat2,
        new BoneWeight(bone, inv.Clone(), 1));

    Assert.That(createdMat1, Is.True);
    Assert.That(createdMat2, Is.False);
    Assert.That(wMat2, Is.SameAs(wMat1));
    Assert.That(wMat1.Equals(wNull1), Is.False);

    var skinWorld = model.Skin.GetOrCreateBoneWeights(
        VertexSpace.RELATIVE_TO_WORLD,
        bone);
    var skinBone = model.Skin.GetOrCreateBoneWeights(
        VertexSpace.RELATIVE_TO_BONE,
        bone);

    Assert.That(skinWorld.VertexSpace, Is.EqualTo(VertexSpace.RELATIVE_TO_WORLD));
    Assert.That(skinBone.VertexSpace, Is.EqualTo(VertexSpace.RELATIVE_TO_BONE));
    Assert.That(skinBone, Is.Not.SameAs(skinWorld));
  }

  [Test]
  public void TestMultiColorAndMultiUvPromotionFromSlotZero() {
    var model = ModelImpl.CreateForViewer();
    var vertex = model.Skin.AddVertex(Vector3.Zero);

    vertex.SetColor(Color.Red);
    vertex.SetColor(1, Color.Blue);

    Assert.That(vertex.ColorCount, Is.EqualTo(2));
    Assert.That(vertex.GetColor(0)?.Rb, Is.EqualTo(255));
    Assert.That(vertex.GetColor(0)?.Bb, Is.EqualTo(0));
    Assert.That(vertex.GetColor(1)?.Rb, Is.EqualTo(0));
    Assert.That(vertex.GetColor(1)?.Bb, Is.EqualTo(255));

    vertex.SetColor(0, (color.IColor?) null);
    Assert.That(vertex.GetColor(0), Is.Null);
    Assert.That(vertex.GetColor(1)?.Bb, Is.EqualTo(255));

    var singleColorVertex = model.Skin.AddVertex(Vector3.One);
    singleColorVertex.SetColor(Color.Green);
    singleColorVertex.SetColor((color.IColor?) null);
    Assert.That(singleColorVertex.ColorCount, Is.EqualTo(0));

    vertex.SetUv(0.25f, 0.5f);
    vertex.SetUv(1, new Vector2(0.75f, 1f));

    Assert.That(vertex.UvCount, Is.EqualTo(2));
    Assert.That(vertex.GetUv(0), Is.EqualTo(new Vector2(0.25f, 0.5f)));
    Assert.That(vertex.GetUv(1), Is.EqualTo(new Vector2(0.75f, 1f)));

    vertex.SetUv((Vector2?) null);
    Assert.That(vertex.GetUv(1), Is.EqualTo(new Vector2(0.75f, 1f)));

    var singleUvVertex = model.Skin.AddVertex(Vector3.UnitX);
    singleUvVertex.SetUv(0.1f, 0.2f);
    singleUvVertex.SetUv((Vector2?) null);
    Assert.That(singleUvVertex.UvCount, Is.EqualTo(0));
  }

  [Test]
  public void TestModelOptionsVertexCountAndCapacity() {
    var populated = ModelImpl.CreateForViewer(new ModelOptions { VertexCount = 5 });
    Assert.That(populated.Skin.Vertices.Count, Is.EqualTo(5));
    Assert.That(populated.Skin.Vertices[4].Index, Is.EqualTo(4));
    Assert.That(populated.Skin.Vertices[4].LocalPosition, Is.EqualTo(Vector3.Zero));

    var reserved = ModelImpl.CreateForViewer(new ModelOptions { VertexCapacity = 5 });
    Assert.That(reserved.Skin.Vertices.Count, Is.EqualTo(0));
  }

  [Test]
  public void TestOpenGlVersionServiceInitEs() {
    var prevEs = OpenGlVersionService.Es;
    var prevMajor = OpenGlVersionService.MajorVersion;
    var prevMinor = OpenGlVersionService.MinorVersion;
    try {
      OpenGlVersionService.Init(true);
      Assert.That(OpenGlVersionService.Es, Is.True);
      Assert.That(OpenGlVersionService.MajorVersion, Is.EqualTo(3));
      Assert.That(OpenGlVersionService.MinorVersion, Is.EqualTo(1));

      OpenGlVersionService.Init(false);
      Assert.That(OpenGlVersionService.Es, Is.False);
    } finally {
      OpenGlVersionService.Init(prevEs, prevMajor, prevMinor);
    }
  }
}

