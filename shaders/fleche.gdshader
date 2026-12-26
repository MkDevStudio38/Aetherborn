shader_type spatial;
render_mode unshaded, shadows_disabled, fog_disabled;
// Flèche de la boussole : lumineuse de jour comme de nuit, un peu plus sombre sur les bords pour garder du volume.

uniform vec3 tint : source_color = vec3(1.0);

void fragment() {
	float facing = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	ALBEDO = mix(tint * 0.45, mix(tint, vec3(1.0), 0.35), facing);
}
