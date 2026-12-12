#version 450

layout (std140, binding = 1) uniform GlobalMatrices {
  mat4 projectionViewMatrix;
};
layout (std140, binding = 2) uniform CurrentMatrices {
  mat4 modelMatrix;
  mat4 boneMatrices[41];  
};

uniform vec3 cameraPosition;
uniform bool isDecal;

layout(location = 0) in vec3 in_Position;
layout(location = 1) in vec3 in_Normal;
layout(location = 2) in vec4 in_Tangent;
layout(location = 3) in ivec3 in_BoneIds;
layout(location = 4) in vec3 in_BoneWeights;
layout(location = 5) in vec2 in_Uv0;

out vec3 vertexPosition;
out vec3 vertexNormal;
out vec3 tangent;
out vec3 binormal;
out vec2 uv0;

void main() {
  mat4 mergedBoneMatrix = boneMatrices[in_BoneIds.x] * in_BoneWeights.x +
                          boneMatrices[in_BoneIds.y] * in_BoneWeights.y +
                          boneMatrices[in_BoneIds.z] * in_BoneWeights.z;

  vec4 skinnedPosition = mergedBoneMatrix * vec4(in_Position, 1);
  vec4 worldPosition = modelMatrix * skinnedPosition;

  gl_Position = projectionViewMatrix * worldPosition;
  if (isDecal) {
    gl_Position.z += .00001 * gl_Position.w; 
  }

  vertexPosition = worldPosition.xyz;

  mat3 vertexNormalModelMatrix = mat3(modelMatrix) * mat3(mergedBoneMatrix);
  vertexNormal = normalize(vertexNormalModelMatrix * in_Normal);
  tangent = normalize(vertexNormalModelMatrix * in_Tangent);
  binormal = cross(vertexNormal, tangent);
  uv0 = in_Uv0;
}
