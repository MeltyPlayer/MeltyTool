#version 450
precision mediump float;

layout (std140, binding = 1) uniform GlobalMatrices {
  mat4 projectionViewMatrix;
};
layout (std140, binding = 2) uniform CurrentMatrices {
  mat4 modelMatrix;
  mat4 boneMatrices[8];  
};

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

struct Texture {
   sampler2D sampler;
  mat3x2 transform2d;
};

uniform sampler2D texture0;
uniform Texture texture1;
uniform vec3 color_GxMaterialColor3;
uniform vec3 color_GxAmbientColor3;
uniform vec3 color_GxColorRegister11;
uniform vec3 color_GxColorRegister10;
uniform vec3 color_GxColorRegister9;
uniform float scalar_GxMaterialAlpha3;
uniform float scalar_GxAlphaRegister11;

in vec3 vertexPosition;
in vec3 vertexNormal;
in vec2 uv0;

out vec4 fragColor;

void getSurfaceToLightNormalAndAttenuation(Light light, vec3 position, vec3 normal, out vec3 surfaceToLightNormal, out float attenuation) {
  vec3 surfaceToLight = light.position - position;
  
  surfaceToLightNormal = (light.sourceType == 3)
    ? -light.normal : normalize(surfaceToLight);

  if (light.attenuationFunction == 0) {
    attenuation = 1.0;
    return;
  }

  // Attenuation is calculated as a fraction, (cosine attenuation) / (distance attenuation).

  // Numerator (Cosine attenuation)
  vec3 cosAttn = light.cosineAttenuation;
  
  vec3 attnDotLhs = (light.attenuationFunction == 1)
    ? normal : surfaceToLightNormal;
  float attn = max(0.0, -dot(attnDotLhs, light.normal));
  vec3 attnPowers = vec3(1, attn, attn*attn);

  float attenuationNumerator = max(0.0, dot(cosAttn, attnPowers));

  // Denominator (Distance attenuation)
  float attenuationDenominator = 1.0;
  if (light.sourceType != 3) {
    vec3 distAttn = light.distanceAttenuation;
    
    if (light.attenuationFunction == 1) {
      if (light.diffuseFunction != 0) {
        distAttn = normalize(distAttn);
      }
      
      attenuationDenominator = dot(distAttn, attnPowers);
    } else {
      float dist2 = dot(surfaceToLight, surfaceToLight);
      float dist = sqrt(dist2);
      attenuationDenominator = dot(distAttn, vec3(1, dist, dist2));
    }
  }

  attenuation = attenuationDenominator != 0.0
    ? attenuationNumerator / attenuationDenominator
    : attenuationNumerator;
}

void getIndividualLightColors(Light light, vec3 position, vec3 normal, float shininess, out vec4 diffuseColor, out vec4 specularColor) {
  if (!light.enabled) {
     diffuseColor = specularColor = vec4(0);
     return;
  }

  vec3 surfaceToLightNormal = vec3(0);
  float attenuation = 0.0;
  getSurfaceToLightNormalAndAttenuation(light, position, normal, surfaceToLightNormal, attenuation);

  float diffuseLightAmount = 1.0;
  if (light.diffuseFunction == 1 || light.diffuseFunction == 2) {
    diffuseLightAmount = max(0.0, dot(normal, surfaceToLightNormal));
  }
  diffuseColor = light.color * diffuseLightAmount * attenuation;
  
  if (light.attenuationFunction != 0 && dot(normal, surfaceToLightNormal) >= 0.0) {
    vec3 surfaceToCameraNormal = normalize(cameraPosition - position);
    float specularLightAmount = pow(max(0.0, dot(reflect(-surfaceToLightNormal, normal), surfaceToCameraNormal)), shininess);
    specularColor = light.color * specularLightAmount * attenuation;
  } else {
    specularColor = vec4(0);
  }
}

void main() {
  // Have to renormalize because the vertex normals can become distorted when interpolated.
  vec3 fragNormal = normalize(vertexNormal);

  vec2 sphericalReflectionUv = acos(normalize(projectionViewMatrix * vec4(fragNormal, 0)).xy) / 3.14159;

  vec4 individualLightDiffuseColors[8];
  vec4 individualLightSpecularColors[8];

  for (int i = 0; i < 8; ++i) {
    vec4 diffuseLightColor = vec4(0);
    vec4 specularLightColor = vec4(0);
    
    getIndividualLightColors(lights[i], vertexPosition, fragNormal, shininess, diffuseLightColor, specularLightColor);
    
    individualLightDiffuseColors[i] = diffuseLightColor;
    individualLightSpecularColors[i] = specularLightColor;
  }

  vec3 colorComponent = clamp(color_GxColorRegister11*(vec3(1.0) + vec3(-1.0)*clamp((color_GxMaterialColor3*clamp((individualLightDiffuseColors[0].rgb + individualLightDiffuseColors[1].rgb + individualLightDiffuseColors[2].rgb + color_GxAmbientColor3), 0.0, 1.0) + vec3(1.0) + vec3(-1.0)*vec3(scalar_GxAlphaRegister11) + texture(texture1.sampler, texture1.transform2d * vec3((sphericalReflectionUv).x, (sphericalReflectionUv).y, 1)).rgb*vec3(scalar_GxAlphaRegister11) + vec3(-1.0)*texture(texture1.sampler, texture1.transform2d * vec3((sphericalReflectionUv).x, (sphericalReflectionUv).y, 1)).rgb*vec3(scalar_GxAlphaRegister11)), 0.0, 1.0)) + texture(texture0, uv0).rgb*clamp((color_GxMaterialColor3*clamp((individualLightDiffuseColors[0].rgb + individualLightDiffuseColors[1].rgb + individualLightDiffuseColors[2].rgb + color_GxAmbientColor3), 0.0, 1.0) + vec3(1.0) + vec3(-1.0)*vec3(scalar_GxAlphaRegister11) + texture(texture1.sampler, texture1.transform2d * vec3((sphericalReflectionUv).x, (sphericalReflectionUv).y, 1)).rgb*vec3(scalar_GxAlphaRegister11) + vec3(-1.0)*texture(texture1.sampler, texture1.transform2d * vec3((sphericalReflectionUv).x, (sphericalReflectionUv).y, 1)).rgb*vec3(scalar_GxAlphaRegister11)), 0.0, 1.0) + color_GxColorRegister10*(vec3(1.0) + vec3(-1.0)*texture(texture1.sampler, texture1.transform2d * vec3((sphericalReflectionUv).x, (sphericalReflectionUv).y, 1)).rgb) + color_GxColorRegister9*texture(texture1.sampler, texture1.transform2d * vec3((sphericalReflectionUv).x, (sphericalReflectionUv).y, 1)).rgb + vec3(-0.5), 0.0, 1.0);

  float alphaComponent = scalar_GxMaterialAlpha3;

  fragColor = vec4(colorComponent, 1);
}