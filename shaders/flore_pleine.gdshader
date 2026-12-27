shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
// Champignons : formes pleines, habillées par la planche « flore ».
#define FLORE
#include "res://shaders/prop.gdshaderinc"
