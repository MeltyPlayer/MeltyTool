#version 450
precision mediump float;

uniform sampler2D texture0;

in vec4 vertexColor0;
in vec2 uv0;

out vec4 fragColor;

void main() {
  vec3 colorComponent = texture(texture0, uv0).rgb*vertexColor0.rgb*vec3(2.0);

  float alphaComponent = 1.0;

  fragColor = vec4(colorComponent, 1);
}