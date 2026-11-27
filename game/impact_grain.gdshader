shader_type spatial;
render_mode unshaded, shadows_disabled;

varying float along;

void vertex() {
    along = VERTEX.z + 0.5;
}

void fragment() {
    float face = max(0.0, dot(normalize(NORMAL), vec3(-0.37, 0.73, 0.57)));
    float hot_tip = 1.0 - smoothstep(0.08, 0.52, along);
    vec3 chip = COLOR.rgb * (0.43 + face * 0.37);
    vec3 ember = COLOR.rgb * (0.20 + 6.1 * hot_tip) +
        vec3(1.14, 0.32, 0.065) * hot_tip * hot_tip;
    ALBEDO = mix(chip, ember, COLOR.a);
}
