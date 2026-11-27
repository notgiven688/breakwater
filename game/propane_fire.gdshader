shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled;

uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler3D turbulence : filter_linear, repeat_enable;
uniform float age;
uniform float seed;
uniform float feed : hint_range(0.0, 1.0) = 0.0;

varying vec3 local_point;
varying flat vec3 local_camera;

void vertex() {
    local_point = VERTEX;
    local_camera = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
}

void fragment() {
    vec3 ray = local_point - local_camera;
    float a = dot(ray, ray);
    float b = dot(local_camera, ray);
    float det = b * b - a * (dot(local_camera, local_camera) - 1.0);
    if (det <= 0.0 || feed < 0.01) discard;
    float root = sqrt(det);
    float first = max(0.0, (-b - root) / a);
    float last = (-b + root) / a;

    float depth = texture(scene_depth, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
    vec4 opaque = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    last = min(last, (-opaque.z / opaque.w) / max(-VERTEX.z, 0.001));
    if (last <= first) discard;

    const int taps = 16;
    float span = (last - first) / float(taps);
    float path = span * sqrt(a);
    vec3 flow = vec3(seed * 0.14, -age * 1.65, seed * 0.39);
    float opacity = 0.0;
    vec3 color = vec3(0.0);
    for (int tap = 0; tap < taps; tap++) {
        vec3 p = local_camera + ray * (first + (float(tap) + 0.5) * span);
        float height = (p.y + 1.0) * 0.5 / feed;
        if (height > 1.0) continue;
        float width = (0.13 + 0.54 * smoothstep(0.02, 0.37, height)) *
            (1.0 - smoothstep(0.44, 1.02, height));
        vec3 flow_at = p * vec3(0.82, 0.46, 0.82) + flow;
        float coarse = texture(turbulence, flow_at).r;
        float fine = texture(turbulence, p * 1.54 + flow * 1.6).r;
        vec2 curl = vec2(sin(height * 7.2 - age * 8.0 + seed),
            cos(height * 5.0 - age * 6.6)) * (0.20 * height * height);
        float radial = length(p.xz - curl);
        float edge = 1.0 - smoothstep(width * 0.47, width + 0.12, radial + (0.52 - coarse) * 0.32);
        float density = edge * smoothstep(0.0, 0.045, height) *
            (1.0 - smoothstep(0.66, 1.0, height)) * (0.53 + 0.66 * fine);
        float core = (1.0 - smoothstep(width * 0.20, width * 0.88 + 0.025, radial)) *
            smoothstep(0.33, 0.67, coarse + fine * 0.15);
        vec3 hot = mix(vec3(1.35, 0.22, 0.035), vec3(3.65, 1.52, 0.36), core);
        vec3 blue = mix(vec3(0.055, 0.23, 1.2), vec3(0.77, 1.66, 3.3), core);
        vec3 flame = mix(blue, hot, smoothstep(0.09, 0.31, height));
        float weight = (1.0 - opacity) * (1.0 - exp(-density * path * 6.5));
        color += weight * flame;
        opacity += weight;
        if (opacity > 0.98) break;
    }
    ALBEDO = color / max(0.001, opacity);
    ALPHA = opacity * feed;
}
