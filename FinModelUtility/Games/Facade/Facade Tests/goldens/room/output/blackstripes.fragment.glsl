#version 450
precision mediump float;

uniform vec4 diffuseColor;
uniform sampler2D diffuseTexture;

out vec4 fragColor;

in vec2 uv0;

void main() {
  fragColor = texture(diffuseTexture, uv0) * diffuseColor;
}