using System.Drawing;
using System.Numerics;

using fin.language.equations.fixedFunction;
using fin.model;
using fin.model.impl;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.shaders.glsl;

public sealed class GlslUtilTests {
  [Test]
  public void TestGetVertexSrcWith5Bones() {
    var model = CreateModelWithBones_(5);
    var material = model.MaterialManager.AddNullMaterial();
    var modelRequirements = ModelRequirements.FromModel(model);
    var shaderRequirements = ShaderRequirements.FromModelAndMaterial(
        model,
        modelRequirements,
        material);

    var vertexSrc = GlslUtil.GetVertexSrc(
        model,
        modelRequirements,
        shaderRequirements);

    var normalizedSrc = vertexSrc.ReplaceLineEndings("\n");
    Assert.IsTrue(normalizedSrc.Contains("in ivec4 in_BoneIds0;"));
    Assert.IsTrue(normalizedSrc.Contains("in int in_BoneIds1;"));
    Assert.IsTrue(normalizedSrc.Contains("in vec4 in_BoneWeights0;"));
    Assert.IsTrue(normalizedSrc.Contains("in float in_BoneWeights1;"));
    Assert.IsTrue(
        normalizedSrc.Contains(
            """
              mat4 mergedBoneMatrix = boneMatrices[in_BoneIds0.x] * in_BoneWeights0.x +
                                      boneMatrices[in_BoneIds0.y] * in_BoneWeights0.y +
                                      boneMatrices[in_BoneIds0.z] * in_BoneWeights0.z +
                                      boneMatrices[in_BoneIds0.w] * in_BoneWeights0.w +
                                      boneMatrices[in_BoneIds1] * in_BoneWeights1;
            """.ReplaceLineEndings("\n")));
  }

  [Test]
  public void TestGetVertexSrcWith6Bones() {
    var model = CreateModelWithBones_(6);
    var material = model.MaterialManager.AddNullMaterial();
    var modelRequirements = ModelRequirements.FromModel(model);
    var shaderRequirements = ShaderRequirements.FromModelAndMaterial(
        model,
        modelRequirements,
        material);

    var vertexSrc = GlslUtil.GetVertexSrc(
        model,
        modelRequirements,
        shaderRequirements);

    var normalizedSrc = vertexSrc.ReplaceLineEndings("\n");
    Assert.IsTrue(normalizedSrc.Contains("in ivec4 in_BoneIds0;"));
    Assert.IsTrue(normalizedSrc.Contains("in ivec2 in_BoneIds1;"));
    Assert.IsTrue(normalizedSrc.Contains("in vec4 in_BoneWeights0;"));
    Assert.IsTrue(normalizedSrc.Contains("in vec2 in_BoneWeights1;"));
    Assert.IsTrue(
        normalizedSrc.Contains(
            """
              mat4 mergedBoneMatrix = boneMatrices[in_BoneIds0.x] * in_BoneWeights0.x +
                                      boneMatrices[in_BoneIds0.y] * in_BoneWeights0.y +
                                      boneMatrices[in_BoneIds0.z] * in_BoneWeights0.z +
                                      boneMatrices[in_BoneIds0.w] * in_BoneWeights0.w +
                                      boneMatrices[in_BoneIds1.x] * in_BoneWeights1.x +
                                      boneMatrices[in_BoneIds1.y] * in_BoneWeights1.y;
            """.ReplaceLineEndings("\n")));
  }

  [Test]
  public void TestGetVertexSrcWithTwoColorsHasConsecutiveLocations() {
    var model = ModelImpl.CreateForViewer();
    var v = model.Skin.AddVertex(Vector3.Zero);
    v.SetColor(0, Color.Red);
    v.SetColor(1, Color.Blue);

    var material = model.MaterialManager.AddFixedFunctionMaterial();
    var equations = material.Equations;
    var color0 = equations.CreateOrGetColorInput(FixedFunctionSource.VERTEX_COLOR_0);
    var color1 = equations.CreateOrGetColorInput(FixedFunctionSource.VERTEX_COLOR_1);
    equations.CreateColorOutput(
        FixedFunctionSource.OUTPUT_COLOR,
        equations.ColorOps.Multiply(color0, color1));

    var modelRequirements = ModelRequirements.FromModel(model);
    var shaderRequirements = ShaderRequirements.FromModelAndMaterial(
        model,
        modelRequirements,
        material);

    var vertexSrc = GlslUtil.GetVertexSrc(
        model,
        modelRequirements,
        shaderRequirements);

    var normalizedSrc = vertexSrc.ReplaceLineEndings("\n");
    Assert.IsTrue(normalizedSrc.Contains("layout(location = 1) in vec4 in_Color0;"));
    Assert.IsTrue(normalizedSrc.Contains("layout(location = 2) in vec4 in_Color1;"));
  }

  private static IModel CreateModelWithBones_(int boneCount) {
    var model = ModelImpl.CreateForViewer();
    var weights = new IBoneWeight[boneCount];
    for (var i = 0; i < boneCount; ++i) {
      var bone = model.Skeleton.Root.AddChild(i, 0, 0);
      weights[i] = new BoneWeight(bone, null, 1f / boneCount);
    }

    var boneWeights = model.Skin.GetOrCreateBoneWeights(
        VertexSpace.RELATIVE_TO_WORLD,
        weights);
    var vertex = model.Skin.AddVertex(Vector3.Zero);
    vertex.SetBoneWeights(boneWeights);
    return model;
  }
}
