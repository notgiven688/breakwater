shader_type spatial;
render_mode unshaded, blend_mix, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled;

uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler3D turbulence : filter_linear, repeat_enable;

varying vec3 local_point;
varying flat vec3 local_camera;
varying flat vec3 state;

void vertex() {
    local_point = VERTEX;
    vec3 half_size = vec3(MODEL_MATRIX[0].x, MODEL_MATRIX[1].y, MODEL_MATRIX[2].z);
    local_camera = (CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz) / half_size;
    state = INSTANCE_CUSTOM.xyz;
}

void fragment() {
    vec3 ray = local_point - local_camera;
    float a = dot(ray, ray);
    float b = dot(local_camera, ray);
    float discriminant = b * b - a * (dot(local_camera, local_camera) - 1.0);
    if (discriminant <= 0.0) discard;
    float root = sqrt(discriminant);
    float view_depth = max(-VERTEX.z, 0.001);
    float start = max(0.09 / view_depth, (-b - root) / a);
    float end = (-b + root) / a;

    float depth = texture(scene_depth, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
    vec4 opaque_surface = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    end = min(end, (-opaque_surface.z / opaque_surface.w) / view_depth);
    if (end <= start) discard;

    float age = state.x;
    float soot = state.z;
    float life = smoothstep(0.0, 0.09, age) * (1.0 - smoothstep(mix(0.22, 0.42, soot), 1.0, age));
    vec3 seed = state.y * vec3(21.73, 13.17, 16.39);
    vec3 drift = vec3(-0.20, -0.62, 0.14) * age;
    const int taps = 8;
    float step_length = (end - start) / float(taps);
    float extinction = step_length * length(VERTEX) * mix(1.55, 2.65, soot);
    float jitter = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
    float opacity = 0.0;
    vec3 color = vec3(0.0);
    for (int tap = 0; tap < taps; tap++) {
        vec3 p = local_camera + ray * (start + (float(tap) + 0.23 + jitter * 0.54) * step_length);
        vec3 coarse = p * (0.38 + age * 0.14) + seed + drift;
        float billow = texture(turbulence, coarse).r;
        float detail = texture(turbulence, p * 1.26 - seed * 0.67 + drift * 1.7).r;
        float body = length((p + vec3(0.06, 0.12, -0.10)) * vec3(1.02, 0.91, 1.12));
        float curl = length((p - vec3(0.19, 0.34, 0.13)) * vec3(1.40, 1.52, 1.32)) + 0.15;
        float shape = min(body, curl) + (0.49 - billow) * 0.63 + (0.50 - detail) * 0.19;
        float edge = (1.0 - smoothstep(0.27, 0.98, shape)) * (1.0 - smoothstep(0.78, 1.0, length(p)));
        float density = edge * smoothstep(0.27, 0.66, billow * 0.73 + detail * 0.27);
        float overhead = texture(turbulence, coarse + vec3(-0.07, 0.135, 0.06)).r;
        float light = clamp(0.58 + (billow - overhead) * 2.2 + p.y * 0.23, 0.16, 1.1);
        vec3 smoke = COLOR.rgb * mix(1.0, 0.62, soot) * (0.25 + light * 0.95);
        smoke += vec3(0.020, 0.029, 0.038) * light * (0.62 + 0.38 * soot);
        float contribution = (1.0 - opacity) * (1.0 - exp(-density * extinction));
        opacity += contribution;
        color += contribution * smoke;
        if (opacity > 0.985) break;
    }
    ALBEDO = color / max(opacity, 0.001);
    ALPHA = opacity * life;
}
