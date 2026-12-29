shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back, diffuse_burley;
#define RICH
#else
render_mode cull_back, diffuse_lambert, specular_disabled, ambient_light_disabled;
#endif
// Cape : même étoffe que prop.gdshader, courbée et parcourue d'ondes de plus en plus amples vers le bas.

uniform sampler2D sheet : filter_linear_mipmap, repeat_disable;
uniform float curl = 0.0;       // cambrure vers l'arrière, en radians du haut au bas
uniform float trail = 0.0;      // traîne de côté
uniform float flap = 0.2;       // ampleur des ondes
uniform float beat = 0.0;       // avancement des ondes : il vient du jeu, leur cadence suit la course
uniform float size = 1.08;      // longueur de l'étoffe
global uniform vec3 ambient_sky;

varying vec3 ambient;

void vertex() {
	float s = clamp(-VERTEX.y, 0.0, size), v = s / size;
	// Arc de cercle : la longueur de l'étoffe ne change pas.
	float a = curl * v, k = max(abs(curl), 0.001) / size;
	vec3 down = vec3(0.0, -sin(a) / k, (1.0 - cos(a)) / k * 1.0);
	vec3 off = vec3(0.0, down.y + s, down.z);
	float wave = sin(beat * 2.0 - s * 5.5 + VERTEX.x * 3.0) * 0.055 + sin(beat * 3.3 - s * 9.0 - VERTEX.x * 6.0) * 0.022;
	off.z += wave * flap * v * v * 1.6;
	off.x += trail * v * v * 0.35 + sin(beat * 1.4 - s * 4.0) * 0.03 * flap * v;
	VERTEX += off;
	float c = cos(a), n = sin(a);
	NORMAL = normalize(vec3(NORMAL.x, NORMAL.y * c + NORMAL.z * n, NORMAL.z * c - NORMAL.y * n) + vec3(0.0, cos(beat * 2.0 - s * 5.5 + VERTEX.x * 3.0) * 0.30 * flap * v * sign(NORMAL.z), 0.0));
	vec3 w = normalize(mat3(MODEL_MATRIX) * NORMAL);
	ambient = ambient_sky * mix(vec3(0.62, 0.58, 0.46), vec3(1.06), w.y * 0.5 + 0.5);
}

void fragment() {
	vec3 c = COLOR.rgb * (0.28 + texture(sheet, UV).rgb * 1.2);
	ALBEDO = c;
#ifdef RICH
	ALBEDO = pow(max(c, vec3(0.0)), vec3(2.2));
	ROUGHNESS = 0.9;
	RIM = 0.5; RIM_TINT = 0.8;
#else
	EMISSION = c * ambient;
#endif
}

#ifndef RICH
void light() {
	float n = clamp(dot(NORMAL, LIGHT) * 0.75 + 0.25, 0.0, 1.0);
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
}

#endif
