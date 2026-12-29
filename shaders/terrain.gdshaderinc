// Terrain lisse et texturé, corps commun des quatre shaders terrain_*.gdshader.
// FINE : relief et relecture en grand, à partir de la qualité moyenne. DISTANT : maillage grossier du lointain.
// Une version par cas, sans « discard » pour le sol proche : la carte graphique écarte alors d'avance ce qui est caché.
// COLOR : teinte du biome, et exposition au ciel dans l'alpha (0 au fond des grottes).
// CUSTOM0 : part de chaque matière (herbe, terre, roche, sable ou neige).
// ground : une couche par matière, couleur autour du gris dans RVB et hauteur dans A.

#include "res://shaders/wind.gdshaderinc"

#ifdef FINE
const float SECOND = 0.06;                   // part à partir de laquelle la deuxième matière est lue
#else
const float SECOND = 0.2;
#endif
const float SIDE_LOG2 = 10.0;                // couches de 1024 pixels

uniform sampler2DArray ground : filter_linear_mipmap, repeat_enable;
#ifdef DISTANT
uniform sampler2D loaded_mask : filter_nearest, repeat_enable;      // se répète : seul compte le voisinage du joueur
uniform float mask_columns = 128.0;
#endif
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

#ifdef RICH
#include "res://shaders/terrain_riche.gdshaderinc"
#else
void fragment() {
#ifdef DISTANT
	// Le lointain s'efface là où le terrain détaillé est chargé.
	if (textureLod(loaded_mask, world_pos.xz / 16.0 / mask_columns, 0.0).r > 0.5) discard;
#endif
	vec3 n = normalize(world_normal);
	vec3 p = world_pos * 0.27;
	// Projection de dessus, ou de côté sur les pentes raides : une seule des deux par pixel, la limite suit le relief de la pierre.
	// La pente réelle du triangle compte autant que la normale lissée, sinon la photo s'étire sous les arêtes.
	vec3 px = dFdx(p), py = dFdy(p);
	vec3 g = cross(px, py);
	g *= inversesqrt(max(dot(g, g), 1e-20));
	vec3 face = abs(n + (dot(g, n) < 0.0 ? -g : g)) * 0.5;
	bool wall = face.y < 0.66;
	vec2 uv = p.xz;
	if (wall) uv = face.x > face.z ? p.zy : p.xy;
	vec2 dx = wall ? (face.x > face.z ? px.zy : px.xy) : px.xz;
	vec2 dy = wall ? (face.x > face.z ? py.zy : py.xy) : py.xz;
	// Les deux matières dominantes ; la seconde n'est lue que si elle compte.
	vec4 m = matter;
	float snow = COLOR.b > COLOR.r ? smoothstep(0.45, 0.62, COLOR.b) : 0.0;      // la neige est froide, le sable le plus pâle reste chaud
	int first = 0, second = 1;
	float a = -1.0, b = -1.0;
	for (int i = 0; i < 4; i++) {
		if (m[i] > a) { b = a; second = first; a = m[i]; first = i; }
		else if (m[i] > b) { b = m[i]; second = i; }
	}
	float la = first == 3 && snow > 0.5 ? 4.0 : float(first), lb = second == 3 && snow > 0.5 ? 4.0 : float(second);
	// Niveau de détail calculé une seule fois : bien plus rapide qu'une lecture avec dérivées sur les petites cartes graphiques.
	float lod = 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-12)) + SIDE_LOG2;
	vec4 tex = textureLod(ground, vec3(uv, la), lod);
	if (b > SECOND) {
		vec4 other = textureLod(ground, vec3(uv, lb), lod);
		// La matière la plus haute l'emporte : la terre se glisse entre les pierres, l'herbe s'arrête en touffes.
		float k = smoothstep(-0.14, 0.14, (b + other.a * 0.45) - (a + tex.a * 0.45));
		tex = mix(tex, other, k);
	}
	float grassy = m.r;
	// De loin, la même photo relue en plus grand casse la répétition du carreau.
	vec3 shade = 1.0 + (tex.rgb - 0.5) * 2.0;
#ifdef FINE
	float dist = length(VERTEX);
	float broad = textureLod(ground, vec3(uv.yx * 0.13 + 0.37, la), lod - 2.94).g;      // 0,13 = 2^-2,94
	shade *= 1.0 + (broad - 0.5) * mix(0.35, 0.9, smoothstep(8.0, 60.0, dist));
#endif
	// L'herbe couchée par le vent brille un peu : on voit passer les rafales.
	shade += grassy * (air.x - 0.35) * 0.12;
	vec3 albedo = COLOR.rgb * max(shade, vec3(0.03));
#ifdef FINE
	// Relief : la hauteur de la photo incline la lumière, sans texture supplémentaire.
	float bump = (1.0 - smoothstep(10.0, 34.0, dist)) * 0.045 * (1.0 - 0.75 * grassy);
	if (bump > 0.0) {
		vec3 vx = dFdx(VERTEX), vy = dFdy(VERTEX), r1 = cross(vy, NORMAL), r2 = cross(NORMAL, vx);
		float det = dot(vx, r1);
		vec3 slope = sign(det) * (dFdx(tex.a) * r1 + dFdy(tex.a) * r2) * bump;
		// Bornée : à la limite de deux matières, l'écart entre pixels voisins n'est pas une pente.
		slope *= min(1.0, abs(det) * 1.2 / max(length(slope), 1e-12));
		NORMAL = normalize(abs(det) * NORMAL - slope);
		albedo *= mix(1.0, 0.62 + tex.a * 0.62, bump * 15.0);      // creux assombris
	}
#endif
	ALBEDO = albedo;
	EMISSION = albedo * ambient_sky * mix(vec3(0.66, 0.62, 0.52), vec3(1.0), n.y * 0.5 + 0.5) * mix(0.05, 1.0, COLOR.a);
	BACKLIGHT = vec3(COLOR.a * air.y);
}

void light() {
	// BACKLIGHT transporte l'exposition au ciel : le soleil n'entre pas dans les grottes.
	float open = LIGHT_IS_DIRECTIONAL ? BACKLIGHT.r : 1.0;
	DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION * LIGHT_COLOR * open / PI;
}
#endif
