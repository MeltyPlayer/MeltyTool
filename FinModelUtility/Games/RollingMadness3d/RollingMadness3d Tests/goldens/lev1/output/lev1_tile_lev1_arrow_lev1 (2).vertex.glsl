#version 450

layout (std140, binding = 1) uniform GlobalMatrices {
  mat4 projectionViewMatrix;
};
layout (std140, binding = 2) uniform CurrentMatrices {
  mat4 modelMatrix;
  mat4 boneMatrices[1];  
};

uniform vec3 cameraPosition;
uniform bool isDecal;

layout(location = 0) in vec3 in_Position;
layout(location = 1) in vec3 in_Normal;
layout(location = 2) in vec2 in_Uv0;
layout(location = 3) in vec2 in_Uv1;

out vec3 vertexPosition;
out vec3 vertexNormal;
out vec2 uv0;
out vec2 uv1;

void main() {

  vec4 worldPosition = modelMatrix * vec4(in_Position, 1);

  gl_Position = projectionViewMatrix * worldPosition;
  if (isDecal) {
    gl_Position.z += .00001 * gl_Position.w; 
  }

  vertexPosition = worldPosition.xyz;

  mat3 vertexNormalModelMatrix = mat3(modelMatrix);
  vertexNormal = normalize(vertexNormalModelMatrix * in_Normal);
  uv0 = in_Uv0;
  uv1 = in_Uv1;
}
