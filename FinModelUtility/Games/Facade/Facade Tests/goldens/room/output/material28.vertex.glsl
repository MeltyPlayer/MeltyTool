#version 450

layout (std140, binding = 1) uniform GlobalMatrices {
  mat4 projectionViewMatrix;
};
layout (std140, binding = 2) uniform CurrentMatrices {
  mat4 modelMatrix;
  mat4 boneMatrices[26];  
};

uniform vec3 cameraPosition;

layout(location = 0) in vec3 in_Position;
layout(location = 1) in int in_BoneIds;
layout(location = 2) in float in_BoneWeights;

out vec3 vertexPosition;

void main() {
  mat4 mergedBoneMatrix = boneMatrices[in_BoneIds] * in_BoneWeights;

  vec4 skinnedPosition = mergedBoneMatrix * vec4(in_Position, 1);
  vec4 worldPosition = modelMatrix * skinnedPosition;

  gl_Position = projectionViewMatrix * worldPosition;

  vertexPosition = worldPosition.xyz;

}
