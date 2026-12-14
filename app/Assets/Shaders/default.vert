attribute vec3 iPosition;
attribute vec3 iNormal;
attribute vec2 iUv;
attribute vec4 iColor;

uniform mat4 uCurrentProjectionMatrix;
uniform mat4 uCurrentModelViewMatrix;
uniform mat4 uCurrentTextureMatrix;

varying vec2 vUv;
varying vec4 vColor;

void main() {
    vec4 texCoord = uCurrentTextureMatrix * vec4(iUv, 0.0, 1.0);
    vUv = texCoord.xy;
    vColor = (length(iColor) > 0.001) ? iColor : vec4(1.0, 1.0, 1.0, 1.0);
    gl_Position = uCurrentProjectionMatrix * uCurrentModelViewMatrix * vec4(iPosition, 1.0);
}
