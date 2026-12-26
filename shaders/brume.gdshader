shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// Brume du château : un rideau circulaire qui le cache, et une nappe au fond de la douve (flat_sheet).

uniform sampler2D noise : filter_linear_mipmap, repeat_enable;
uniform float veil = 1.0;                     // 0 : dissipée
uniform bool flat_sheet = false;
uniform float inner = 27.0;
uniform float outer = 38.0;
global uniform vec3 sky_horizon;

varying vec3 local;

void vertex() {
	local = VERTEX;
}

void fragment() {
	float a;
	if (flat_sheet) {
		float r = length(local.xz);
		vec2 p = local.xz * 0.045;
		float n = texture(noise, p + vec2(TIME * 0.011, TIME * 0.006)).g * 0.6 + texture(noise, p * 2.3 - vec2(TIME * 0.017, 0.0)).g * 0.4;
		a = smoothstep(inner, inner + 3.0, r) * (1.0 - smoothstep(outer - 3.0, outer, r)) * smoothstep(0.15, 0.75, n + 0.12);
	} else {
		// UV.x fait le tour sans couture : un nombre entier de répétitions.
		float h = local.y / 18.0 + 0.5;           // 0 au pied, 1 en haut
		float n = texture(noise, vec2(UV.x * 5.0 + TIME * 0.004, h * 0.55 - TIME * 0.008)).g * 0.6 + texture(noise, vec2(UV.x * 11.0 - TIME * 0.009, h * 1.2 + TIME * 0.006)).g * 0.4;
		a = smoothstep(1.0, 0.35, h + (n - 0.5) * 0.7);
		// La brume se déchire en se levant.
		a *= smoothstep(1.0 - veil - 0.25, 1.0 - veil + 0.05, n * 0.8 + 0.1);
	}
	ALBEDO = mix(sky_horizon, vec3(dot(sky_horizon, vec3(0.33))) * vec3(0.92, 0.97, 1.06), 0.6);
	ALPHA = clamp(a, 0.0, 1.0) * veil;
}
