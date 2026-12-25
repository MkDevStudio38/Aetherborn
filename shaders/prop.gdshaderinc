// Corps commun de prop.gdshader et leaf.gdshader.
// Décor et personnages. La teinte vient des sommets, le détail et la découpe de la planche « sheet ».

uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform float sway = 0.0;
uniform float glow = 0.0;
global uniform vec3 ambient_sky;

varying vec3 ambient;

void vertex() {
	vec3 n = normalize(mat3(MODEL_MATRIX) * NORMAL);
	// Lumière du ciel par-dessus, reflet plus chaud et plus sombre du sol par-dessous.
	ambient = ambient_sky * mix(vec3(0.62, 0.58, 0.46), vec3(1.06), n.y * 0.5 + 0.5);
	if (sway > 0.0) {
		vec3 origin = MODEL_MATRIX[3].xyz;
		float bend = sway * VERTEX.y * VERTEX.y * 0.02;
		VERTEX.x += sin(TIME * 1.6 + origin.x * 0.7 + origin.z * 0.4) * bend;
		VERTEX.z += cos(TIME * 1.3 + origin.z * 0.6) * bend * 0.6;
	}
}

void fragment() {
	vec4 t = texture(sheet, UV);
#ifdef CUTOUT
	if (t.a < 0.38) discard;
#endif
	// Godot retourne la normale des faces arrière : on la remet, une feuille reçoit la même lumière des deux côtés.
	if (!FRONT_FACING) NORMAL = -NORMAL;
	vec3 c = COLOR.rgb * (0.28 + t.r * 1.2);
	ALBEDO = c;
	EMISSION = c * (ambient + glow);
}

void light() {
	// Lumière adoucie : les feuillages et les visages ne tombent pas dans le noir à contre-jour.
	float n = clamp(dot(NORMAL, LIGHT) * 0.75 + 0.25, 0.0, 1.0);
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
}
