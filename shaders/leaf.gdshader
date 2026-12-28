shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_disabled, diffuse_burley;
#define RICH
#else
render_mode cull_disabled, diffuse_lambert, specular_disabled, ambient_light_disabled;
#endif
// Feuillages et herbes, découpés par la transparence de la planche.
#define CUTOUT
#include "res://shaders/prop.gdshaderinc"
