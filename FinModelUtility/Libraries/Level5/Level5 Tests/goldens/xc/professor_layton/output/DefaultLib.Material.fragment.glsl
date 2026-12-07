#version 450
precision mediump float;

struct Light {
  // 0x00 (vec3 needs to be 16-byte aligned)
  vec3 position;
  bool enabled;

  // 0x10 (vec3 needs to be 16-byte aligned)
  vec3 normal;
  int sourceType;

  // 0x20 (vec4 needs to be 16-byte aligned)
  vec4 color;
  
  // 0x30 (vec3 needs to be 16-byte aligned)
  vec3 cosineAttenuation;
  int diffuseFunction;

  // 0x40 (vec3 needs to be 16-byte aligned)
  vec3 distanceAttenuation;
  int attenuationFunction;
};

layout (std140, binding = 3) uniform Lights {
  Light lights[8];
  vec4 ambientLightColor;
  float useLighting;
};

uniform vec3 cameraPosition;
uniform bool hasSpecular;
uniform float shininess;
uniform sampler2D texture0;

in vec4 vertexColor0;
in vec2 uv0;

out vec4 fragColor;

void main() {
  vec3 colorComponent = (ambientLightColor.rgb*vec3(0.2) + vec3(0.5))*texture(texture0, uv0).rgb*vertexColor0.rgb*vec3(0.5)*vec3(2.0);

  float alphaComponent = texture(texture0, uv0).a*vertexColor0.a*0.5*2.0;

  fragColor = vec4(colorComponent, alphaComponent);
}