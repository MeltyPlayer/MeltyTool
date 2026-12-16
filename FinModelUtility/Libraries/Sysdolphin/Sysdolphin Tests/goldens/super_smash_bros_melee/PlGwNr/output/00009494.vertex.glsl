#version 450

layout (std140, binding = 1) uniform GlobalMatrices {
  mat4 projectionViewMatrix;
};
layout (std140, binding = 2) uniform CurrentMatrices {
  mat4 modelMatrix;
  mat4 boneMatrices[54];  
};

uniform vec3 cameraPosition;

layout(location = 0) in vec3 in_Position;
layout(location = 1) in ivec2 in_BoneIds;
layout(location = 2) in vec2 in_BoneWeights;

out vec3 vertexPosition;

void main() {
  mat4 mergedBoneMatrix = boneMatrices[in_BoneIds.x] * in_BoneWeights.x +
                          boneMatrices[in_BoneIds.y] * in_BoneWeights.y;

  vec4 skinnedPosition = mergedBoneMatrix * vec4(in_Position, 1);
  vec4 worldPosition = modelMatrix * skinnedPosition;

  gl_Position = projectionViewMatrix * worldPosition;

  vertexPosition = worldPosition.xyz;

}
