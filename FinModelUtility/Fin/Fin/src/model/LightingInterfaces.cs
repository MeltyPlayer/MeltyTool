using System.Collections.Generic;
using System.Numerics;

using fin.color;
using fin.math.xyz;

using readOnly;

namespace fin.model;

public enum LightSourceType {
  UNDEFINED,
  POSITION,
  RAY,
  LINE,
}

public enum AttenuationFunction {
  NONE,
  SPECULAR,
  SPOT,
}

public enum DiffuseFunction {
  NONE,
  SIGNED,
  CLAMP,
}

[GenerateReadOnly]
public partial interface ILighting {
  new IReadOnlyList<ILight> Lights { get; }

  ILight CreateLight();

  new IColor AmbientLightColor { get; set; }
  new float AmbientLightStrength { get; set; }
}

[GenerateReadOnly]
public partial interface ILight {
  new string Name { get; }
  ILight SetName(string name);

  new bool Enabled { get; set; }
  new bool IsViewerSpace { get; set; }

  new LightSourceType SourceType { get; }

  [Const]
  bool TryGetPosition(out Vector3 position);
  ILight SetPosition(in Vector3 position);
  void ClearPosition();

  [Const]
  bool TryGetNormal(out Vector3 normal);
  ILight SetNormal(in Vector3 normal);
  void ClearNormal();

  new float Strength { get; set; }

  new IColor Color { get; }
  ILight SetColor(IColor color);

  Vector3 CosineAttenuation { get; set; }
  Vector3 DistanceAttenuation { get; set; }

  new AttenuationFunction AttenuationFunction { get; }
  ILight SetAttenuationFunction(AttenuationFunction attenuationFunction);
  new DiffuseFunction DiffuseFunction { get; }
  ILight SetDiffuseFunction(DiffuseFunction diffuseFunction);
}