shader_type canvas_item;
render_mode unshaded;

void fragment() {
    float left = 1.0 - smoothstep(0.10, 0.72, UV.x);
    float edges = smoothstep(0.35, 0.78, length((UV - 0.5) * vec2(0.95, 1.0)));
    COLOR = vec4(0.016, 0.027, 0.039, 0.17 + left * 0.77 + edges * 0.055);
}
