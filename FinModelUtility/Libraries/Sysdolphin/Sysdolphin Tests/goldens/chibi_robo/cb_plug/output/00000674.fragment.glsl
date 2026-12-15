#version 450
precision mediump float;

uniform mat4 viewMatrix;

uniform sampler2D texture0;

in vec3 vertexPosition;
in vec3 vertexNormal;

out vec4 fragColor;

void main() {
  // Have to renormalize because the vertex normals can become distorted when interpolated.
  vec3 fragNormal = normalize(vertexNormal);

  vec2 sphericalReflectionUv = normalize(mat3(viewMatrix) * fragNormal).xy * vec2(0.5, -0.5) + 0.5;

  vec3 colorComponent = texture(texture0, sphericalReflectionUv).rgb;

  float alphaComponent = 1.0;

  fragColor = vec4(colorComponent, 1);

  if (!(alphaComponent > 0.0)) {
    discard;
  }
}