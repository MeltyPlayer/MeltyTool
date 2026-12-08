#version 450
#extension GL_ARB_bindless_texture : require
layout(bindless_sampler) uniform;
layout(bindless_image) uniform;
precision mediump float;

uniform sampler2D texture0;

in vec2 uv0;

out vec4 fragColor;

void main() {
  vec3 colorComponent = vec3(0.0);

  float alphaComponent = texture(texture0, uv0).a;

  fragColor = vec4(colorComponent, alphaComponent);

  if (!(alphaComponent > 0.01)) {
    discard;
  }
}