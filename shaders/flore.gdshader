shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled, ambient_light_disabled;
// Herbes, fougères et fleurs, découpées dans la planche « flore ».
#define CUTOUT
#define FLORE
#include "res://shaders/prop.gdshaderinc"
