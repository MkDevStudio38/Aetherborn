shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled, ambient_light_disabled;
// Feuillages et herbes, découpés par la transparence de la planche.
#define CUTOUT
#include "res://shaders/prop.gdshaderinc"
