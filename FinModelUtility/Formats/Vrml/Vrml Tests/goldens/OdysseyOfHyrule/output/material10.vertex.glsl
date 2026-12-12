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

out vec3 vertexPosition;
out vec3 vertexNormal;

void main() {

  vec4 worldPosition = modelMatrix * vec4(in_Position, 1);

  gl_Position = projectionViewMatrix * worldPosition;
  if (isDecal) {
    gl_Position.z += .00001 * gl_Position.w; 
  }

  vertexPosition = worldPosition.xyz;

  mat3 vertexNormalModelMatrix = mat3(modelMatrix);
  vertexNormal = normalize(vertexNormalModelMatrix * in_Normal);
}
