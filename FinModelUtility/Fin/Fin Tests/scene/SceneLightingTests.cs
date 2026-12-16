using System.Linq;
using System.Numerics;

using fin.io.bundles;
using fin.model;
using fin.model.impl;
using fin.scene.instance;
using fin.shaders.glsl;
using fin.ui;

using NUnit.Framework;

namespace fin.scene;

public sealed class SceneLightingTests {
  [Test]
  public void TestAttachToCameraHeadlightTracksRotationAsSpotlight() {
    var camera = new Camera {
        Position = new Vector3(1, 2, 3),
        YawDegrees = 0,
        PitchDegrees = 0,
    };

    var scene = SceneImpl.CreateForViewer();
    var area = scene.AddArea();
    var owner = area.AddRootNode();
    var lighting = scene.CreateLighting();
    var headlight = lighting.CreateLight();
    headlight.AttachToCameraHeadlight(owner);

    using var instance = new SceneInstanceImpl(scene);
    instance.Tick();

    Assert.That(headlight.IsViewerSpace, Is.True);
    Assert.That(headlight.AttenuationFunction, Is.EqualTo(AttenuationFunction.SPOT));
    Assert.That(headlight.SourceType, Is.EqualTo(LightSourceType.RAY));

    headlight.TryGetPosition(out var position);
    headlight.TryGetNormal(out var normalBeforeRotating);
    Assert.That(position, Is.EqualTo(camera.Position));
    Assert.That(normalBeforeRotating, Is.EqualTo(camera.Normal));

    var initialNormal = camera.Normal;
    camera.YawDegrees = 45;
    instance.Tick();

    headlight.TryGetNormal(out var normalAfterRotating);
    Assert.That(normalAfterRotating, Is.EqualTo(camera.Normal));
    Assert.That(camera.Normal, Is.Not.EqualTo(initialNormal));
  }

  [Test]
  public void TestGetIndividualLightColorsNegatesLightNormalForSpotAttenuation() {
    var glsl = GlslUtil.GetGetIndividualLightColorsFunction();

    Assert.That(glsl, Does.Contain("max(0.0, -dot(attnDotLhs, light.normal))"));
    Assert.That(glsl, Does.Not.Contain("float attn = dot(attnDotLhs, light.normal);"));
    Assert.That(glsl, Does.Contain("attenuationDenominator != 0.0"));
  }

  [Test]
  public void TestCreateDefaultLightingUsesUnitXAttenuation() {
    var model = ModelImpl.CreateForViewer();
    var mat = model.MaterialManager.AddFixedFunctionMaterial();
    mat.Equations.CreateColorOutput(
        FixedFunctionSource.OUTPUT_COLOR,
        mat.Equations.CreateOrGetColorInput(
            FixedFunctionSource.LIGHT_DIFFUSE_COLOR_1));

    var scene = SceneImpl.CreateForViewer();
    var area = scene.AddArea();
    var owner = area.AddRootNode();
    owner.AddSceneModel(model);

    var lighting = scene.CreateDefaultLighting(() => owner);
    Assert.That(lighting, Is.Not.Null);

    var light = lighting!.Lights[1];
    Assert.That(light.Enabled, Is.True);
    Assert.That(light.CosineAttenuation, Is.EqualTo(Vector3.UnitX));
    Assert.That(light.DistanceAttenuation, Is.EqualTo(Vector3.UnitX));
  }
}

