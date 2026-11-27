#[compute]
#version 450

#include "motion_blur_common.glslinc"

layout(local_size_x = 16, local_size_y = 16) in;

layout(rgba16f, set = 0, binding = 0) uniform restrict readonly image2D scene_color;
layout(rgba16f, set = 0, binding = 1) uniform restrict writeonly image2D snapshot;
layout(rg16f, set = 0, binding = 2) uniform restrict readonly image2D motion;
layout(rg16f, set = 0, binding = 3) uniform restrict writeonly image2D tile_motion;

shared vec2 spans[256];

void main() {
    ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
    uint index = gl_LocalInvocationIndex;
    vec2 span = vec2(0.0);
    if (all(lessThan(pixel, ivec2(settings.frame.xy)))) {
        imageStore(snapshot, pixel, imageLoad(scene_color, pixel));
        span = shutter_span(imageLoad(motion, pixel).xy, pixel);
    }
    spans[index] = span;
    barrier();

    for (uint step = 128; step > 0; step >>= 1) {
        if (index < step && dot(spans[index + step], spans[index + step]) > dot(spans[index], spans[index])) {
            spans[index] = spans[index + step];
        }
        barrier();
    }
    if (index == 0) imageStore(tile_motion, ivec2(gl_WorkGroupID.xy), vec4(spans[0], 0.0, 0.0));
}
