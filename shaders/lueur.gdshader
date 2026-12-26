shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled;
// Halo de magie : plus vif au bord (sphères d'explosion) ou au centre (projectiles), selon « rim ».

uniform vec3 tint : source_color = vec3(1.0);
uniform float power = 1.0;
uniform float rim = 1.0;

void fragment() {
	float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float edge = mix(facing * facing, pow(1.0 - facing, 1.5) * smoothstep(0.0, 0.3, facing) * 1.5, rim);
	float swirl = 0.8 + 0.2 * sin(UV.y * 34.0 + UV.x * 25.0 + TIME * 14.0);
	ALBEDO = tint * edge * swirl * power + vec3(0.6) * pow(facing, 6.0) * (1.0 - rim) * power;
}
