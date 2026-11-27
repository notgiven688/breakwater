shader_type spatial;
render_mode unshaded, cull_front, depth_draw_never, depth_test_disabled, shadows_disabled;

uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler3D turbulence : filter_linear, repeat_enable;
uniform float age;
uniform float seed;
uniform int surface_count;
uniform float surface_pressure;
uniform vec4 surface_planes[3];
uniform vec4 surface_faces[3];
uniform vec4 surface_axes[3];

varying vec3 local_point;
varying flat vec3 local_camera;
varying flat vec3 volume_origin;
varying flat vec3 volume_scale;

void vertex() {
    local_point = VERTEX;
    local_camera = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
    volume_origin = MODEL_MATRIX[3].xyz;
    volume_scale = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
}

void fragment() {
    vec3 ray = local_point - local_camera;
    float a = dot(ray, ray);
    float b = dot(local_camera, ray);
    float discriminant = b * b - a * (dot(local_camera, local_camera) - 1.0);
    if (discriminant <= 0.0) discard;
    float root = sqrt(discriminant);
    float start = max(0.0, (-b - root) / a);
    float end = (-b + root) / a;

    float depth = texture(scene_depth, SCREEN_UV).r;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
    vec3 ndc = vec3(SCREEN_UV, depth) * 2.0 - 1.0;
#else
    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
#endif
    vec4 opaque = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
    end = min(end, (-opaque.z / opaque.w) / max(-VERTEX.z, 0.001));
    if (end <= start) discard;

    float heat = 1.0 - smoothstep(0.11, 0.79, age);
    float opacity = 0.0;
    vec3 color = vec3(0.0);
    const int taps = 12;
    float step_length = (end - start) / float(taps);
    float path = step_length * sqrt(a);
    vec3 flow = vec3(seed * 9.73, -age * 0.37 + seed * 5.21, seed * 13.13);
    for (int tap = 0; tap < taps; tap++) {
        vec3 p = local_camera + ray * (start + (float(tap) + 0.5) * step_length);
        vec3 coarse = p * 0.55 + flow;
        float billow = texture(turbulence, coarse).r;
        float detail = texture(turbulence, p * 1.38 - flow * 0.74).r;
        float body = length(p * vec3(1.23, 1.06, 1.20) + vec3(0.10, 0.19, -0.07));
        float rising_lobe = length((p - vec3(0.16, 0.43, -0.11)) * vec3(1.47, 1.04, 1.32)) + 0.17;
        float outline = min(body, rising_lobe) + (0.52 - billow) * 1.21 + (0.49 - detail) * 0.29;
        float edge = (1.0 - smoothstep(0.45, 0.97, outline)) * (1.0 - smoothstep(0.83, 1.0, length(p)));
        float density = edge * smoothstep(0.31, 0.61, billow * 0.77 + detail * 0.23);
        float sheet = 0.0;
        vec3 world_point = volume_origin + p * volume_scale;
        for (int side = 0; side < surface_count; side++) {
            vec4 plane = surface_planes[side];
            vec4 face = surface_faces[side];
            vec4 axis = surface_axes[side];
            vec3 offset = world_point - face.xyz;
            float outside = max(abs(dot(offset, axis.xyz)) - axis.w,
                abs(dot(offset, cross(plane.xyz, axis.xyz))) - face.w);
            float within = 1.0 - smoothstep(-0.045, 0.14, outside);
            float gap = dot(world_point, plane.xyz) - plane.w;
            density *= mix(1.0, smoothstep(-0.04, 0.075, gap), within);
            sheet = max(sheet, within * smoothstep(0.015, 0.14, gap) * (1.0 - smoothstep(0.16, 0.49, gap)));
        }
        density *= 1.0 + sheet * surface_pressure * 1.15;
        float hot_gas = smoothstep(0.32, 0.72, billow + detail * 0.20 - body * 0.17);
        float flame = smoothstep(0.08, 0.63, heat * (hot_gas + sheet * surface_pressure * 0.21)) * heat;
        float sky_side = clamp(0.36 + (billow - texture(turbulence, coarse + vec3(-0.07, 0.10, -0.05)).r) * 1.7
            + p.y * 0.20, 0.13, 0.84);
        vec3 soot = mix(vec3(0.037, 0.027, 0.025), vec3(0.23, 0.18, 0.14), sky_side);
        vec3 fire = mix(vec3(0.54, 0.054, 0.009), vec3(3.25, 1.17, 0.21),
            smoothstep(0.38, 1.0, hot_gas * heat));
        float weight = (1.0 - opacity) * (1.0 - exp(-density * path * 6.2));
        color += weight * mix(soot, fire, flame);
        opacity += weight;
        if (opacity > 0.99) break;
    }

    ALBEDO = color / max(0.001, opacity);
    ALPHA = opacity * (1.0 - smoothstep(0.52, 1.0, age));
}
