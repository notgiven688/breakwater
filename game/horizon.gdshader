shader_type sky;

#include "res://harbor_projection.gdshaderinc"
uniform sampler2D harbor : source_color, filter_linear_mipmap, repeat_disable;

void sky() {
    COLOR = harbor_matte(harbor, EYEDIR, storm_sky(harbor, EYEDIR));
}
