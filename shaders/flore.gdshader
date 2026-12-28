shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_disabled, diffuse_burley;
#define RICH
#else
render_mode cull_disabled, diffuse_lambert, specular_disabled, ambient_light_disabled;
#endif
// Herbes, fougères et fleurs, découpées dans la planche « flore ».
#define CUTOUT
#define FLORE
#include "res://shaders/prop.gdshaderinc"
