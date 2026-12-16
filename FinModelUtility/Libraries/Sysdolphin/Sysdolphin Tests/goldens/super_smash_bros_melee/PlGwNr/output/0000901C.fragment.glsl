#version 450
precision mediump float;

uniform vec3 color_teamColor;
out vec4 fragColor;

void main() {
  vec3 colorComponent = color_teamColor;

  float alphaComponent = 1.0;

  fragColor = vec4(colorComponent, 1);

  if (!(alphaComponent > 0.0)) {
    discard;
  }
}