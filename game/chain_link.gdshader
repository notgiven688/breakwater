shader_type spatial;
render_mode cull_disabled;

varying vec2 panel_at;

void vertex() {
    panel_at = VERTEX.xy;
}

void fragment() {
    vec2 p = panel_at;
    vec2 wire = abs(fract(vec2(p.x + p.y, p.x - p.y) * 5.1 + 0.5) - 0.5);
    float distance_to_wire = min(wire.x, wire.y);
    ALBEDO = vec3(0.19, 0.23, 0.25);
    METALLIC = 0.63;
    ROUGHNESS = 0.47;
    ALPHA = 1.0 - smoothstep(0.040, 0.075 + fwidth(distance_to_wire), distance_to_wire);
    ALPHA_SCISSOR_THRESHOLD = 0.46;
}
