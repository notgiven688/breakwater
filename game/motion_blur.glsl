#[compute]
#version 450

#include "motion_blur_common.glslinc"

layout(local_size_x = 8, local_size_y = 8) in;

layout(rgba16f, set = 0, binding = 0) uniform restrict writeonly image2D scene_color;
layout(rgba16f, set = 0, binding = 1) uniform restrict readonly image2D snapshot;
layout(rg16f, set = 0, binding = 2) uniform restrict readonly image2D motion;
layout(rg16f, set = 0, binding = 3) uniform restrict readonly image2D tile_motion;
layout(set = 0, binding = 4) uniform sampler2D depth_buffer;

float view_depth(ivec2 pixel) {
    float reversed_depth = texelFetch(depth_buffer, pixel, 0).r;
    float near_plane = settings.clip.x;
    float far_plane = settings.clip.y;
    return (near_plane * far_plane) / mix(near_plane, far_plane, reversed_depth);
}

void main() {
    ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
    ivec2 size = ivec2(settings.frame.xy);
    if (any(greaterThanEqual(pixel, size))) return;

    vec2 own_span = shutter_span(imageLoad(motion, pixel).xy, pixel);
    float own_speed = length(own_span);
    vec2 span = own_span;
    float fastest = own_speed;
    // Adjacent tiles let a small foreground object contribute to its own trailing edge.
    ivec2 tile = pixel / 16;
    ivec2 last_tile = imageSize(tile_motion) - 1;
    for (int y = -1; y <= 1; y++) {
        for (int x = -1; x <= 1; x++) {
            vec2 other = imageLoad(tile_motion, clamp(tile + ivec2(x, y), ivec2(0), last_tile)).xy;
            float speed = length(other);
            if (speed > fastest + 1.5) {
                span = other;
                fastest = speed;
            }
        }
    }
    if (fastest < 1.25) return;

    vec4 center = imageLoad(snapshot, pixel);
    vec3 color = center.rgb * 2.0;
    float total = 2.0;
    float center_depth = view_depth(pixel);
    float depth_tolerance = 0.04 + center_depth * 0.021;
    float blur_on_surface = smoothstep(0.8, 2.2, own_speed);
    const int taps = 10;
    for (int index = 0; index < taps; index++) {
        float t = (float(index) + 0.5) * (2.0 / float(taps)) - 1.0;
        // The local vector follows the surface. The tile vector finds off-pixel foreground coverage.
        ivec2 along_surface = pixel + ivec2(round(own_span * (t * 0.55)));
        ivec2 along_trail = pixel - ivec2(round(span * abs(t)));
        if (blur_on_surface > 0.0 && along_surface != pixel && all(greaterThanEqual(along_surface, ivec2(0))) &&
            all(lessThan(along_surface, size))) {
            float depth_delta = abs(view_depth(along_surface) - center_depth);
            vec2 sample_span = shutter_span(imageLoad(motion, along_surface).xy, along_surface);
            float same_motion = 1.0 - smoothstep(1.25, 2.2 + own_speed * 0.48, length(sample_span - own_span));
            float same_depth = 1.0 - smoothstep(depth_tolerance * 0.45, depth_tolerance, depth_delta);
            float weight = same_depth * same_motion * blur_on_surface * (1.0 - abs(t) * 0.60);
            color += imageLoad(snapshot, along_surface).rgb * weight;
            total += weight;
        }
        if (index < taps / 2 && fastest > own_speed + 1.5 && along_trail != pixel &&
            all(greaterThanEqual(along_trail, ivec2(0))) && all(lessThan(along_trail, size))) {
            float foreground = smoothstep(depth_tolerance * 0.35, depth_tolerance, center_depth - view_depth(along_trail));
            if (foreground <= 0.0) continue;
            vec2 sample_span = shutter_span(imageLoad(motion, along_trail).xy, along_trail);
            vec2 to_pixel = vec2(pixel - along_trail);
            float distance = length(to_pixel);
            float reach = dot(sample_span, to_pixel) / distance;
            float side = length(sample_span - reach * to_pixel / distance);
            float coverage = smoothstep(distance - 0.25, distance + 1.5, reach) *
                (1.0 - smoothstep(1.0, 3.5, side));
            float weight = foreground * coverage * (1.0 - abs(t) * 0.62) * 0.58;
            color += imageLoad(snapshot, along_trail).rgb * weight;
            total += weight;
        }
    }
    imageStore(scene_color, pixel, vec4(color / total, center.a));
}
