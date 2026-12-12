using System.Collections.Generic;
using System.Drawing;
using System.Numerics;

using fin.color;
using fin.math.xyz;
using fin.schema.vector;

namespace fin.model.impl;

public partial class ModelImpl<TVertex> {
  public IReadOnlyLighting? Lighting { get; }
}

public sealed class LightingImpl : ILighting {
  private readonly List<ILight> lights_ = [];

  public IReadOnlyList<ILight> Lights => this.lights_;

  public ILight CreateLight() {
    var light = new LightImpl();
    this.lights_.Add(light);
    return light;
  }

  public float AmbientLightStrength { get; set; } = .1f;

  public IColor AmbientLightColor { get; set; } =
    FinColor.FromSystemColor(Color.White);

  private sealed class LightImpl : ILight {
    public string Name { get; private set; }

    public ILight SetName(string name) {
      this.Name = name;
      return this;
    }

    public bool Enabled { get; set; } = true;
    public bool IsViewerSpace { get; set; }

    public LightSourceType SourceType { get; private set; }

    private void UpdateSourceType_() {
      if (this.hasPosition_ && this.hasNormal_) {
        this.SourceType = LightSourceType.RAY;
      } else if (this.hasPosition_) {
        this.SourceType = LightSourceType.POSITION;
      } else if (this.hasNormal_) {
        this.SourceType = LightSourceType.LINE;
      } else {
        this.SourceType = LightSourceType.UNDEFINED;
      }
    }

    private bool hasPosition_;
    private Vector3 position_;

    public bool TryGetPosition(out Vector3 position) {
      if (this.hasPosition_) {
        position = this.position_;
        return true;
      }

      position = Vector3.Zero;
      return false;
    }

    public ILight SetPosition(in Vector3 position) {
      this.hasPosition_ = true;
      this.position_ = position;
      this.UpdateSourceType_();
      return this;
    }

    public void ClearPosition() {
      this.hasPosition_ = false;
      this.position_ = Vector3.Zero;
      this.UpdateSourceType_();
    }

    private bool hasNormal_;
    private Vector3 normal_;

    public bool TryGetNormal(out Vector3 normal) {
      if (this.hasNormal_) {
        normal = this.normal_;
        return true;
      }

      normal = Vector3.Zero;
      return false;
    }

    public ILight SetNormal(in Vector3 normal) {
      this.hasNormal_ = true;
      this.normal_ = normal;
      this.UpdateSourceType_();
      return this;
    }

    public void ClearNormal() {
      this.hasNormal_ = false;
      this.normal_ = Vector3.Zero;
      this.UpdateSourceType_();
    }

    public float Strength { get; set; } = 1;

    public IColor Color { get; private set; } =
      FinColor.FromRgbaFloats(1, 1, 1, 1);

    public ILight SetColor(IColor color) {
      this.Color = color;
      return this;
    }

    public Vector3 CosineAttenuation { get; set; }
    public Vector3 DistanceAttenuation { get; set; }

    public AttenuationFunction AttenuationFunction { get; private set; } =
      AttenuationFunction.NONE;

    public ILight SetAttenuationFunction(
        AttenuationFunction attenuationFunction) {
      this.AttenuationFunction = attenuationFunction;
      return this;
    }

    public DiffuseFunction DiffuseFunction { get; private set; } =
      DiffuseFunction.CLAMP;

    public ILight SetDiffuseFunction(DiffuseFunction diffuseFunction) {
      this.DiffuseFunction = diffuseFunction;
      return this;
    }
  }
}