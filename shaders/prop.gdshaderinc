// Corps commun de prop.gdshader et leaf.gdshader.
// Décor et personnages. La teinte vient des sommets, le détail et la découpe de la planche « sheet ».

#include "res://shaders/wind.gdshaderinc"
#include "res://shaders/relief.gdshaderinc"
#if defined(RICH) && defined(FLORE)
#include "res://shaders/pre.gdshaderinc"
varying vec2 ground_at;
#endif

uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform float sway = 0.0;
uniform float glow = 0.0;
global uniform vec3 ambient_sky;
#ifdef FLORE
// Plantes basses : elles rapetissent à l'approche de cette distance au lieu de disparaître d'un coup.
uniform float reach = 10000.0;
uniform float sheen = 0.0;
varying float cut;
#endif

varying vec3 ambient;
varying float sun;

void vertex() {
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
#ifdef FLORE
	// Sur une pente, une touffe reste droite mais reçoit la lumière du sol qui la porte.
	mat3 stand = mat3(MODEL_MATRIX);
	n = normalize(n + normalize(cross(stand[2], stand[0])) - normalize(stand[1]));
	NORMAL = inverse(stand) * n;
	float away = distance(CAMERA_POSITION_WORLD, MODEL_MATRIX[3].xyz) / reach;
	VERTEX *= 1.0 - smoothstep(0.7, 1.0, away);
	// De loin l'image réduite des brins pâlit : on en garde davantage.
	cut = mix(0.45, 0.2, clamp(away * 1.4, 0.0, 1.0));
#endif
	// Lumière du ciel par-dessus, reflet plus chaud et plus sombre du sol par-dessous.
	ambient = ambient_sky * mix(vec3(0.62, 0.58, 0.46), vec3(1.06), n.y * 0.5 + 0.5);
	vec3 origin = MODEL_MATRIX[3].xyz;
#if defined(RICH) && defined(FLORE)
	ground_at = origin.xz;
#endif
	sun = sunlit(origin.xz, TIME);
	if (sway > 0.0) {
		// Le vent souffle dans une seule direction pour tout le monde : on la ramène dans le repère du modèle.
		float g = gust(origin.xz, TIME), phase = origin.x * 0.7 + origin.z * 0.4;
#ifdef FLORE
		phase += VERTEX.x * 1.4 + VERTEX.z * 1.1;
#endif
		// Les hautes cimes plient à peine, les herbes davantage. La cadence reste fixe : la multiplier par la rafale
		// ferait vibrer les arbres de plus en plus vite à mesure que TIME grandit.
		float bend = sway * VERTEX.y * VERTEX.y * 0.016 / (1.0 + VERTEX.y * 0.9);
		vec3 push = vec3(g * 1.1 + sin(TIME * 1.3 + phase) * (0.2 + 0.4 * g), 0.0, cos(TIME * 1.05 + phase) * 0.25) * bend;
#if defined(CUTOUT) && !defined(FLORE)
		// Le feuillage ondule doucement, loin du tronc seulement ; la phase varie sans saut pour ne pas déformer les bouquets.
		vec3 leaf = VERTEX * 1.1 + phase;
		float loose = smoothstep(0.35, 1.3, length(VERTEX.xz)) * clamp(VERTEX.y - 0.2, 0.0, 1.0);
		push += vec3(sin(TIME * 1.7 + leaf.x + leaf.y), sin(TIME * 2.1 + leaf.z + leaf.x) * 0.7, cos(TIME * 1.5 + leaf.y + leaf.z)) * (0.025 + 0.055 * g) * loose;
#endif
		mat3 basis = mat3(MODEL_MATRIX);
		VERTEX += (push * basis) / dot(basis[1], basis[1]);
	}
}

void fragment() {
	vec4 t = texture(sheet, UV);
#ifdef CUTOUT
#ifdef FLORE
	if (t.a < cut) discard;
#else
	if (t.a < 0.38) discard;
#endif
#endif
	// Godot retourne la normale des faces arrière : on la remet, une feuille reçoit la même lumière des deux côtés.
	if (!FRONT_FACING) NORMAL = -NORMAL;
#ifdef FLORE
	// Planche « flore » : un gris moyen laisse la teinte intacte. L'opacité des sommets dit ce qui ne luit pas.
	vec3 c = COLOR.rgb * t.rgb * 2.0;
#ifdef RICH
	EMISSION = c * glow * (1.0 - COLOR.a);
#else
	EMISSION = c * (ambient + glow * (1.0 - COLOR.a));
#endif
#else
	vec3 c = COLOR.rgb * (0.28 + t.rgb * 1.2);
#ifdef RICH
	EMISSION = c * glow;
#else
	EMISSION = c * (ambient + glow);
#endif
#endif
	ALBEDO = c;
#ifdef RICH
	c = real(c);
#ifdef FLORE
	// Les touffes vertes prennent la teinte de la prairie qui les entoure ; les fleurs gardent la leur.
	c = mix(c, pasture(c, ground_at), smoothstep(1.0, 1.25, c.g / max(max(c.r, c.b), 0.001)));
#endif
	ALBEDO = c;
	ROUGHNESS = 0.82;
	SPECULAR = 0.3;
#ifdef CUTOUT
	// Une feuille laisse passer le soleil : elle s'allume à contre-jour. L'opacité des sommets dit la pénombre du houppier.
#ifdef FLORE
	BACKLIGHT = c * vec3(0.40, 0.44, 0.20);
#else
	BACKLIGHT = c * vec3(0.55, 0.62, 0.22);
#endif
	ROUGHNESS = 0.8;
	SPECULAR = 0.08;
#ifndef FLORE
	AO = clamp(COLOR.a, 0.0, 1.0);
	BACKLIGHT *= clamp(COLOR.a, 0.0, 1.0);
#endif
#else
	vec2 e = relief_step(textureSize(sheet, 0), UV);
	vec2 slope = (vec2(dot(texture(sheet, UV + vec2(e.x, 0.0)).rgb, vec3(0.33)), dot(texture(sheet, UV + vec2(0.0, e.y)).rgb, vec3(0.33))) - dot(texture(sheet, UV).rgb, vec3(0.33))) / e;
	NORMAL = relief(NORMAL, VERTEX, UV, slope, 0.03);
#endif
#endif
}

#ifndef RICH
void light() {
	// Lumière adoucie : les feuillages et les visages ne tombent pas dans le noir à contre-jour.
	float n = clamp(dot(NORMAL, LIGHT) * 0.75 + 0.25, 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) n *= sun;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
#if defined(FLORE) && !defined(CUTOUT)
	SPECULAR_LIGHT += pow(max(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0), 36.0) * sheen * n * ATTENUATION * LIGHT_COLOR / PI;
#endif
}
#endif
