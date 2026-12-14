using System.Collections.Generic;
using System.Numerics;

using fin.model.impl;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.shaders.glsl;

public sealed class ModelRequirementsTests {
  [Test]
  public void TestValueEqualityAcrossDistinctModelsWithSameShape() {
    var modelA = ModelImpl.CreateForViewer();
    var vA = modelA.Skin.AddVertex(Vector3.Zero);
    vA.SetLocalNormal(Vector3.UnitY);
    vA.SetUv(Vector2.Zero);

    var modelB = ModelImpl.CreateForViewer();
    var vB = modelB.Skin.AddVertex(Vector3.UnitX);
    vB.SetLocalNormal(Vector3.UnitZ);
    vB.SetUv(Vector2.One);

    var reqA = ModelRequirements.FromModel(modelA);
    var reqB = ModelRequirements.FromModel(modelB);

    Assert.AreEqual(reqA, reqB);
    Assert.AreEqual(reqA.GetHashCode(), reqB.GetHashCode());

    var cache = new Dictionary<(IModelRequirements, int), string> {
        [(reqA, 1)] = "cached"
    };
    Assert.IsTrue(cache.ContainsKey((reqB, 1)));
  }

  [Test]
  public void TestInequalityWhenRequirementsDiffer() {
    var modelA = ModelImpl.CreateForViewer();
    modelA.Skin.AddVertex(Vector3.Zero).SetLocalNormal(Vector3.UnitY);

    var modelB = ModelImpl.CreateForViewer();
    modelB.Skin.AddVertex(Vector3.Zero);

    var reqA = ModelRequirements.FromModel(modelA);
    var reqB = ModelRequirements.FromModel(modelB);

    Assert.AreNotEqual(reqA, reqB);
  }
}

