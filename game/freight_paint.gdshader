shader_type spatial;

uniform sampler2D photo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D detail_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D properties : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 coat : source_color;
varying vec3 local_point;

void vertex() {
    local_point = VERTEX;
}

void fragment() {
    vec2 uv = UV * 0.56;
    vec3 sample_color = texture(photo, uv).rgb;
    vec3 arm = texture(properties, uv).rgb;
    float value = dot(sample_color, vec3(0.2126, 0.7152, 0.0722));
    float rust = smoothstep(0.015, 0.086, sample_color.r - sample_color.g);
    float runoff = sin(uv.x * 46.0 + sin(uv.y * 5.1) * 0.72) * 0.5 + 0.5;
    float dirty = mix(0.77, 1.0, smoothstep(-1.4, -0.23 + runoff * 0.18, local_point.y));
    ALBEDO = mix(coat.rgb * (0.47 + value * 2.41) * dirty, vec3(0.19, 0.082, 0.034), rust * 0.64);
    ROUGHNESS = clamp(0.24 + arm.g * 0.49 + rust * 0.15, 0.31, 0.88);
    METALLIC = 0.30 + rust * 0.17;
    CLEARCOAT = (1.0 - rust) * (0.14 + runoff * 0.28) * dirty;
    CLEARCOAT_ROUGHNESS = 0.24 + arm.g * 0.16;
    AO = mix(arm.r, 1.0, 0.21);
    NORMAL_MAP = texture(detail_normal, uv).rgb;
    NORMAL_MAP_DEPTH = 0.80;
}
