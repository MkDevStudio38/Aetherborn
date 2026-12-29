shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back, diffuse_burley;
#define RICH
#else
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
#endif
// Champignons : formes pleines, habillées par la planche « flore ».
#define FLORE
#include "res://shaders/prop.gdshaderinc"
