using System.Numerics;

using fin.model;
using fin.shaders.glsl;

namespace fin.ui.rendering.gl.ubo;

public sealed class LightsUbo : IDisposable {
  private const int SIZE_OF_LIGHT = (UboUtil.SIZE_OF_VECTOR3 + 4) +
                                    (UboUtil.SIZE_OF_VECTOR3 + 4) +
                                    UboUtil.SIZE_OF_VECTOR4 +
                                    (UboUtil.SIZE_OF_VECTOR3 + 4) +
                                    (UboUtil.SIZE_OF_VECTOR3 + 4);

  private const int SIZE_OF_BUFFER
      = SIZE_OF_LIGHT * MaterialConstants.MAX_LIGHTS +
        UboUtil.SIZE_OF_VECTOR4 +
        4;

  private readonly GlUbo impl_
      = new(SIZE_OF_BUFFER, GlslConstants.UBO_LIGHTS_BINDING_INDEX);

  ~LightsUbo() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() => this.impl_.Dispose();

  public void UpdateData(IReadOnlyLighting? lighting,
                         in Matrix4x4 modelMatrix) {
    var offset = 0;
    Span<byte> buffer = stackalloc byte[SIZE_OF_BUFFER];

    if (lighting == null) {
      offset += SIZE_OF_LIGHT * MaterialConstants.MAX_LIGHTS;
      UboUtil.AppendVector4(buffer, ref offset, Vector4.One);
      UboUtil.AppendFloat(buffer, ref offset, 0);
    } else {
      var lights = lighting.Lights;
      for (var i = 0; i < MaterialConstants.MAX_LIGHTS; ++i) {
        AddLightToBuffer_(buffer,
                          ref offset,
                          i < lights?.Count ? lights[i] : null,
                          in modelMatrix);
      }

      var ambientLightColor = new Vector4(lighting.AmbientLightColor.Rf,
                                          lighting.AmbientLightColor.Gf,
                                          lighting.AmbientLightColor.Bf,
                                          lighting.AmbientLightColor.Af) *
                              lighting.AmbientLightStrength;
      UboUtil.AppendVector4(buffer, ref offset, ambientLightColor);
      UboUtil.AppendFloat(buffer, ref offset, 1);
    }

    this.impl_.UpdateDataIfChanged(buffer);
  }

  public void Bind() => this.impl_.Bind();

  private static void AddLightToBuffer_(Span<byte> buffer,
                                        ref int offset,
                                        IReadOnlyLight? light,
                                        in Matrix4x4 modelMatrix) {
    if (light == null) {
      offset += UboUtil.SIZE_OF_VECTOR3;
      UboUtil.AppendBool(buffer, ref offset, false);
      offset += SIZE_OF_LIGHT - UboUtil.SIZE_OF_VECTOR3 - sizeof(int);
      return;
    }

    var rawPosition = light.Position != null
        ? new Vector3(light.Position.X, light.Position.Y, light.Position.Z)
        : Vector3.Zero;
    var position = light.Position != null && !light.IsViewerSpace
        ? Vector3.Transform(rawPosition, modelMatrix)
        : rawPosition;
    UboUtil.AppendVector3(buffer, ref offset, in position);
    UboUtil.AppendBool(buffer, ref offset, light.Enabled);

    var rawNormal = light.Normal != null
        ? new Vector3(light.Normal.X, light.Normal.Y, light.Normal.Z)
        : Vector3.Zero;
    var normal = light.Normal != null && !light.IsViewerSpace
        ? Vector3.TransformNormal(rawNormal, modelMatrix)
        : rawNormal;
    if (normal.LengthSquared() > 0) {
      normal = Vector3.Normalize(normal);
    }
    UboUtil.AppendVector3(buffer, ref offset, in normal);
    UboUtil.AppendInt(buffer, ref offset, (int) light.SourceType);

    var lightColor = new Vector4(light.Color.Rf,
                                 light.Color.Gf,
                                 light.Color.Bf,
                                 light.Color.Af) *
                     light.Strength;
    UboUtil.AppendVector4(buffer, ref offset, lightColor);

    UboUtil.AppendVector3(buffer, ref offset, light.CosineAttenuation);
    UboUtil.AppendInt(buffer, ref offset, (int) light.DiffuseFunction);

    UboUtil.AppendVector3(buffer, ref offset, light.DistanceAttenuation);
    UboUtil.AppendInt(buffer, ref offset, (int) light.AttenuationFunction);
  }
}