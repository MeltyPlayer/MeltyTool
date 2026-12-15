#version 450
precision mediump float;

uniform mat4 viewMatrix;


struct Texture {
   sampler2D sampler;
  mat4 transform3d;
};

vec2 transformUv3d(mat4 transform3d, vec2 inUv) {
  vec4 rawTransformedUv = (transform3d * vec4(inUv, 0, 1));

  // We need to manually divide by w for perspective correction!
  return rawTransformedUv.xy / rawTransformedUv.w;
}

uniform Texture texture0;

in vec3 vertexPosition;
in vec3 vertexNormal;

out vec4 fragColor;

void main() {
  // Have to renormalize because the vertex normals can become distorted when interpolated.
  vec3 fragNormal = normalize(vertexNormal);

  vec2 sphericalReflectionUv = normalize(mat3(viewMatrix) * fragNormal).xy * vec2(0.5, -0.5) + 0.5;

  vec3 colorComponent = texture(texture0.sampler, transformUv3d(texture0.transform3d, sphericalReflectionUv)).rgb;

  float alphaComponent = 1.0;

  fragColor = vec4(colorComponent, 1);

  if (!(alphaComponent > 0.0)) {
    discard;
  }
}