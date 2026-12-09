#version 450
precision mediump float;

uniform vec3 cameraPosition;
uniform vec3 color_3dsColor0;
uniform float scalar_3dsAlpha0;

in vec3 vertexPosition;
in vec3 vertexNormal;
in vec4 vertexColor0;

out vec4 fragColor;

void main() {
  // Have to renormalize because the vertex normals can become distorted when interpolated.
  vec3 fragNormal = normalize(vertexNormal);

  float cosNormalView = max(0.0, dot(fragNormal, normalize(cameraPosition - vertexPosition)));

  vec3 colorComponent = clamp(color_3dsColor0, 0.0, 1.0);

  float alphaComponent = vertexColor0.a*(cosNormalView > 0.172549 ? (cosNormalView > 0.7098039 ? vec3(cosNormalView*2.059281 + -1.361686) : vec3(cosNormalView*0.1861314 + -0.0321168)) : vec3(0.0)).r*scalar_3dsAlpha0;

  fragColor = vec4(colorComponent, alphaComponent);
}