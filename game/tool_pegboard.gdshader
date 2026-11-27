shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

varying vec3 surface_point;
varying flat vec3 surface_normal;

void vertex() {
    surface_point = VERTEX;
    surface_normal = NORMAL;
}

void fragment() {
    vec2 cell = fract((surface_point.xy + vec2(0.019, 0.008)) / 0.041) - 0.5;
    float hole = length(cell);
    float antialias = clamp(fwidth(hole), 0.015, 0.15);
    float face = step(0.9, abs(surface_normal.z));
    float opening = face * (1.0 - smoothstep(0.100 - antialias, 0.100 + antialias, hole));
    float edge = face * (1.0 - smoothstep(0.12, 0.177, hole));
    float wear = 0.92 + 0.08 * sin(surface_point.x * 7.0 + sin(surface_point.y * 11.0));
    ALBEDO = mix(vec3(0.090, 0.13, 0.15) * wear + edge * 0.035, vec3(0.009, 0.011, 0.012), opening);
    METALLIC = mix(0.44, 0.05, opening);
    ROUGHNESS = mix(0.64, 0.92, opening);
}
