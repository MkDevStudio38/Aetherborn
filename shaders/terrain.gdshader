shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
// Terrain lisse et texturé.
// COLOR : teinte du biome, et exposition au ciel dans l'alpha (0 au fond des grottes).
// CUSTOM0 : part de chaque matière (herbe, terre, roche, sable ou neige), rangées dans les canaux de « ground ».

#include "res://shaders/wind.gdshaderinc"

uniform sampler2D ground : filter_linear_mipmap, repeat_enable;
uniform bool distant = false;               // maillage grossier du lointain
uniform sampler2D loaded_mask : filter_nearest, repeat_disable;
uniform float mask_half_columns = 96.0;
global uniform vec3 ambient_sky;

varying vec3 world_pos;
varying vec3 world_normal;
varying vec4 matter;
varying vec2 air;                            // rafale, et soleil entre les nuages

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = NORMAL;
	matter = CUSTOM0;
	air = vec2(gust(world_pos.xz, TIME), sunlit(world_pos.xz, TIME));
}

void fragment() {
	if (distant) {
		// Le lointain s'efface là où le terrain détaillé est chargé.
		vec2 uv = (world_pos.xz / 16.0 + mask_half_columns) / (mask_half_columns * 2.0);
		if (texture(loaded_mask, uv).r > 0.5) discard;
	}
	vec3 n = normalize(world_normal);
	vec3 p = world_pos * 0.24;
	vec2 dx = dFdx(p.xz), dy = dFdy(p.xz);
	vec4 tex = vec4(0.5);
	// Vue de dessus partout, plus une projection de côté sur les seules pentes : une ou deux lectures par pixel.
	float side = smoothstep(0.80, 0.62, abs(n.y));
	if (side < 0.99) tex = textureGrad(ground, p.xz, dx, dy);
	vec3 px = dFdx(p), py = dFdy(p);
	if (side > 0.01) {
		bool facing_x = abs(n.x) > abs(n.z);
		vec4 wall = facing_x ? textureGrad(ground, p.zy, px.zy, py.zy) : textureGrad(ground, p.xy, px.xy, py.xy);
		tex = mix(tex, wall, side);
	}
	// La matière la plus haute l'emporte : l'herbe s'arrête en touffes, la terre se glisse entre les pierres.
	vec4 w = matter * (0.25 + tex);
	float top = max(max(w.r, w.g), max(w.b, w.a));
	w = max(w - top * 0.72, 0.0);
	w /= dot(w, vec4(1.0));
	float detail = dot(tex, w);
	float contrast = dot(w, vec4(1.35, 1.15, 1.5, mix(0.8, 0.22, smoothstep(0.45, 0.62, COLOR.b))));   // rides marquées sur le sable, à peine sur la neige
	float d = 1.0 + (detail - 0.5) * contrast;
	// L'herbe couchée par le vent brille un peu : on voit passer les rafales.
	d += w.r * (air.x - 0.35) * 0.16;
	// Creux un peu froids, reliefs un peu chauds, comme sur une peinture.
	vec3 albedo = COLOR.rgb * mix(vec3(d * 0.96, d, d * 1.08), vec3(d * 1.03, d * 1.01, d * 0.93), clamp(detail, 0.0, 1.0));
	ALBEDO = albedo;
	EMISSION = albedo * ambient_sky * mix(vec3(0.66, 0.62, 0.52), vec3(1.0), n.y * 0.5 + 0.5) * mix(0.05, 1.0, COLOR.a);
	BACKLIGHT = vec3(COLOR.a * air.y);
}

void light() {
	// BACKLIGHT transporte l'exposition au ciel : le soleil n'entre pas dans les grottes.
	float open = LIGHT_IS_DIRECTIONAL ? BACKLIGHT.r : 1.0;
	DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION * LIGHT_COLOR * open / PI;
}
