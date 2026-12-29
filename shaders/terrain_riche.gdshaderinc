// Sol du rendu riche : projection sur trois faces, relief et rugosité tirés des photos, carreaux décalés pour casser la répétition.
uniform sampler2DArray relief_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D meadow : filter_linear_mipmap_anisotropic, repeat_enable;   // la prairie a sa propre photo
#include "res://shaders/pre.gdshaderinc"

float soft_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec4 h = fract(sin(vec4(dot(i, vec2(127.1, 311.7)), dot(i + vec2(1, 0), vec2(127.1, 311.7)), dot(i + vec2(0, 1), vec2(127.1, 311.7)), dot(i + vec2(1), vec2(127.1, 311.7)))) * 43758.5);
	return mix(mix(h.x, h.y, f.x), mix(h.z, h.w, f.x), f.y);
}

// Deux copies décalées de la même photo, fondues selon un bruit lent.
void sheet_at(vec2 uv, vec2 dx, vec2 dy, float layer, float pick, out vec4 col, out vec4 rel) {
#ifdef DISTANT
	col = layer < 0.5 ? textureGrad(meadow, uv, dx, dy) : textureGrad(ground, vec3(uv, layer), dx, dy);
	rel = textureGrad(relief_map, vec3(uv, layer), dx, dy);
#else
	float l = pick * 8.0, i = floor(l), k = smoothstep(0.25, 0.75, fract(l));
	vec2 oa = sin(vec2(3.0, 7.0) * i), ob = sin(vec2(3.0, 7.0) * (i + 1.0));
	if (layer < 0.5) col = mix(textureGrad(meadow, uv + oa, dx, dy), textureGrad(meadow, uv + ob, dx, dy), k);
	else col = mix(textureGrad(ground, vec3(uv + oa, layer), dx, dy), textureGrad(ground, vec3(uv + ob, layer), dx, dy), k);
	rel = mix(textureGrad(relief_map, vec3(uv + oa, layer), dx, dy), textureGrad(relief_map, vec3(uv + ob, layer), dx, dy), k);
#endif
}

void fragment() {
#ifdef DISTANT
	if (textureLod(loaded_mask, world_pos.xz / 16.0 / mask_columns, 0.0).r > 0.5) discard;
#endif
	vec3 n = normalize(world_normal);
	vec3 p = world_pos * 0.36;
	vec3 px = dFdx(p), py = dFdy(p);
	vec3 w = pow(abs(n), vec3(6.0));
	// Une face à peine visible n'est pas lue : la plupart des points n'en lisent qu'une.
	w = max(w / (w.x + w.y + w.z) - 0.12, vec3(0.0));
	w /= w.x + w.y + w.z;
	float snow = COLOR.b > COLOR.r ? smoothstep(0.45, 0.62, COLOR.b) : 0.0;
	float pick = soft_noise(world_pos.xz * 0.11 + world_pos.y * 0.05);
	vec4 best = vec4(0.5), best_r = vec4(0.5, 0.5, 0.9, 1.0);
	vec3 bend = vec3(0.0);
	float total = 0.0, top = 0.0;
	vec4 col = vec4(0.0), rel = vec4(0.0);
	vec4 m = max(matter, vec4(0.0));
	m /= max(dot(m, vec4(1.0)), 0.001);
	for (int i = 0; i < 4; i++) {
		if (m[i] < 0.1) continue;
		float layer = i == 3 && snow > 0.5 ? 4.0 : float(i);
		vec4 c = vec4(0.0), r = vec4(0.0), cc, rr;
		vec3 b = vec3(0.0);
		if (w.y > 0.0) { sheet_at(p.xz, px.xz, py.xz, layer, pick, cc, rr); c += cc * w.y; r += rr * w.y; vec2 t = rr.xy * 2.0 - 1.0; b += vec3(t.x, 0.0, t.y) * w.y; }
		if (w.x > 0.0) { sheet_at(p.zy, px.zy, py.zy, layer, pick, cc, rr); c += cc * w.x; r += rr * w.x; vec2 t = rr.xy * 2.0 - 1.0; b += vec3(0.0, t.y, t.x) * w.x; }
		if (w.z > 0.0) { sheet_at(p.xy, px.xy, py.xy, layer, pick, cc, rr); c += cc * w.z; r += rr * w.z; vec2 t = rr.xy * 2.0 - 1.0; b += vec3(t.x, t.y, 0.0) * w.z; }
		// La matière la plus haute l'emporte.
		float k = pow(m[i] * (0.35 + c.a), 4.0);
		col += c * k; rel += r * k; bend += b * k; total += k;
	}
	total = max(total, 1e-6);
	col /= total; rel /= total; bend /= total;
	float dist = length(VERTEX);
	float grassy = m.r;
	// Les rides du sable, claires et serrées, papillotent dès qu'on avance : elles s'adoucissent, surtout au loin.
	float sandy = m.a * (1.0 - snow);
	vec3 shade = 1.0 + (col.rgb - 0.5) * mix(2.0, mix(1.3, 0.8, smoothstep(4.0, 40.0, dist)), sandy);
	// Grandes nuances : prairie plus sèche ou plus grasse, roche plus sombre par endroits.
	float broad = soft_noise(world_pos.xz * 0.035) * 0.6 + soft_noise(world_pos.xz * 0.16 + 9.0) * 0.4;
	vec3 tone = mix(vec3(0.86, 0.9, 0.84), vec3(1.14, 1.08, 0.98), broad);
	shade += grassy * (air.x - 0.35) * 0.1;
	// Sous les brins, le sol reste sombre et uni.
	shade = mix(shade, vec3(mix(0.8, 0.88, smoothstep(2.0, 13.0, dist))), grassy * mix(0.5, 0.85, smoothstep(2.0, 13.0, dist)));
	// Au bord d'un triangle lointain, une teinte peut déborder sous zéro : son exposant n'aurait pas de valeur, et ce seul point ferait un grand halo.
	vec3 base = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2));
	ALBEDO = mix(base, pasture(base, world_pos.xz), grassy) * pow(max(shade, vec3(0.05)), vec3(2.2)) * tone;
	vec3 wn = normalize(n + bend * mix(1.0, 0.5, max(grassy, sandy)) * (1.0 - smoothstep(6.0, 70.0, dist) * 0.8));
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);
	// Un grain de sable ou de terre qui brille s'allume et s'éteint d'une image à l'autre : seules la roche et la neige gardent un reflet.
	float shiny = m.b + m.a * snow;
	ROUGHNESS = mix(clamp(rel.b, 0.35, 1.0), 1.0, max(1.0 - shiny, smoothstep(10.0, 80.0, dist)) * 0.7);
	SPECULAR = mix(0.08, 0.35, shiny);
	AO = clamp(COLOR.a, 0.0, 1.0) * mix(1.0, rel.a, 0.8);
	AO_LIGHT_AFFECT = 0.25;
}
