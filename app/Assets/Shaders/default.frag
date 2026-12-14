uniform sampler2D uTexture;
uniform float uOpacity;
uniform float uBrightness;
uniform int uIsLight;

varying vec2 vUv;
varying vec4 vColor;

void main() {
    vec4 tex = texture2D(uTexture, vUv);
    float op = (uOpacity > 0.0) ? uOpacity : 1.0;
    float br = (uBrightness > 0.0) ? uBrightness : 1.0;
    vec4 col = tex * vColor * vec4(br, br, br, op);
    if (col.a < 0.01) discard;
    gl_FragColor = col;
}
