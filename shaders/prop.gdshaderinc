// Corps commun de prop.gdshader et leaf.gdshader.
// Décor et personnages. La teinte vient des sommets, le détail et la découpe de la planche « sheet ».

#include "res://shaders/wind.gdshaderinc"

uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform float sway = 0.0;
uniform float glow = 0.0;
global uniform vec3 ambient_sky;

varying vec3 ambient;
varying float sun;

void vertex() {
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	// Lumière du ciel par-dessus, reflet plus chaud et plus sombre du sol par-dessous.
	ambient = ambient_sky * mix(vec3(0.62, 0.58, 0.46), vec3(1.06), n.y * 0.5 + 0.5);
	vec3 origin = MODEL_MATRIX[3].xyz;
	sun = sunlit(origin.xz, TIME);
	if (sway > 0.0) {
		// Le vent souffle dans une seule direction pour tout le monde : on la ramène dans le repère du modèle.
		float g = gust(origin.xz, TIME), phase = origin.x * 0.7 + origin.z * 0.4;
		// Les hautes cimes plient à peine, les herbes davantage. La cadence reste fixe : la multiplier par la rafale
		// ferait vibrer les arbres de plus en plus vite à mesure que TIME grandit.
		float bend = sway * VERTEX.y * VERTEX.y * 0.016 / (1.0 + VERTEX.y * 0.9);
		vec3 push = vec3(g * 1.1 + sin(TIME * 1.3 + phase) * (0.2 + 0.4 * g), 0.0, cos(TIME * 1.05 + phase) * 0.25) * bend;
#ifdef CUTOUT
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
	if (t.a < 0.38) discard;
#endif
	// Godot retourne la normale des faces arrière : on la remet, une feuille reçoit la même lumière des deux côtés.
	if (!FRONT_FACING) NORMAL = -NORMAL;
	vec3 c = COLOR.rgb * (0.28 + t.rgb * 1.2);
	ALBEDO = c;
	EMISSION = c * (ambient + glow);
}

void light() {
	// Lumière adoucie : les feuillages et les visages ne tombent pas dans le noir à contre-jour.
	float n = clamp(dot(NORMAL, LIGHT) * 0.75 + 0.25, 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) n *= sun;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
}
