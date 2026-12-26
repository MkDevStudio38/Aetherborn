shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
// Petites vies du décor. Chaque exemplaire est un sprite dont le trajet se calcule ici, dans une boîte qui suit le joueur.
// INSTANCE_CUSTOM : quatre nombres au hasard, fixes pour chaque exemplaire.

uniform int kind;                               // voir Ambience.Kind
uniform float amount = 0.0;                     // part des exemplaires affichés
uniform vec3 viewer;
uniform vec3 box;                               // demi-largeur, hauteur, base sous le joueur
uniform vec3 light : source_color = vec3(1.0);

varying vec4 rnd;
varying float shown;
varying float beat;

const int LEAF = 0, BUTTERFLY = 1, FIREFLY = 2, SNOW = 3, MOTE = 4, SAND = 5, BIRD = 6;

void vertex() {
	rnd = INSTANCE_CUSTOM;
	float t = TIME, size = 0.1, turn = 0.0;
	vec3 at = vec3(rnd.x * box.x * 2.0, rnd.y * box.y, rnd.z * box.x * 2.0);
	vec2 stretch = vec2(1.0);
	beat = 1.0;
	if (kind == LEAF) {
		at += vec3(t * 0.9 + sin(t * 1.3 + rnd.w * 40.0) * 0.6, -t * (0.55 + rnd.w * 0.4), cos(t * 1.1 + rnd.x * 30.0) * 0.6);
		turn = t * (1.0 + rnd.w * 2.0) + rnd.x * 6.0;
		stretch.x = 0.35 + 0.65 * abs(sin(t * 2.1 + rnd.z * 20.0));
		size = 0.13;
	} else if (kind == BUTTERFLY) {
		float a = t * (0.35 + rnd.w * 0.3) + rnd.x * 40.0;
		at += vec3(sin(a) * 2.6 + sin(a * 2.7) * 0.7, 0.35 * sin(t * 2.3 + rnd.z * 20.0) + 0.2 * sin(t * 5.1 + rnd.x * 9.0), cos(a * 0.8) * 2.6);
		beat = abs(sin(t * 11.0 + rnd.y * 20.0));
		stretch.x = 0.18 + 0.82 * beat;
		turn = 0.35 * sin(a * 1.7);
		size = 0.13;
	} else if (kind == FIREFLY) {
		float a = t * 0.4 + rnd.x * 50.0;
		at += vec3(sin(a) * 1.4, 0.4 * sin(a * 1.9), cos(a * 1.3) * 1.4);
		beat = smoothstep(0.1, 0.9, sin(t * (1.1 + rnd.w) + rnd.z * 40.0));
		size = 0.38;
	} else if (kind == SNOW) {
		at += vec3(t * 0.7 + sin(t * 0.9 + rnd.w * 40.0) * 0.4, -t * (0.9 + rnd.w * 0.6), cos(t * 0.8 + rnd.x * 30.0) * 0.4);
		size = 0.05 + 0.04 * rnd.w;
	} else if (kind == MOTE) {
		at += vec3(sin(t * 0.21 + rnd.w * 40.0), sin(t * 0.17 + rnd.x * 30.0) * 0.6, cos(t * 0.19 + rnd.z * 20.0)) * 0.8;
		size = 0.022 + 0.02 * rnd.w;
	} else if (kind == SAND) {
		at += vec3(t * (5.0 + rnd.w * 3.0), 0.12 * sin(t * 2.0 + rnd.x * 30.0), t * 1.3);
		stretch.x = 16.0;
		size = 0.05;
	} else {
		// Vols de sept oiseaux qui tournent en rond, haut dans le ciel.
		float flock = floor(float(INSTANCE_ID) / 7.0), a = t * 0.13 + flock * 2.1 + rnd.x * 0.35;
		at = vec3(fract(flock * 0.37) * box.x * 2.0, box.y * (0.6 + 0.3 * fract(flock * 0.61)) + rnd.y * 5.0 + 2.0 * sin(t * 0.4 + rnd.z * 9.0), fract(flock * 0.73) * box.x * 2.0);
		at.xz += vec2(cos(a), sin(a)) * (34.0 + rnd.z * 8.0);
		beat = sin(t * 7.0 + rnd.w * 30.0) * smoothstep(-0.3, 0.4, sin(t * 0.6 + rnd.x * 12.0));   // battements, puis vol plané
		size = 1.5;
	}
	// La boîte se répète autour du joueur : ce qui sort d'un côté revient de l'autre.
	vec3 rel = at;
	rel.xz = mod(at.xz - viewer.xz, box.x * 2.0) - box.x;
	rel.y = kind == BIRD ? at.y : mod(at.y, box.y) - box.z;
	float edge = kind == BIRD ? 1.0 : smoothstep(1.0, 0.75, length(rel.xz) / box.x) * smoothstep(0.7, 1.6, length(rel)) * smoothstep(1.5, 3.5, length((VIEW_MATRIX * vec4(viewer + rel, 1.0)).xyz));
	shown = step(rnd.w, amount) * edge;
	vec3 centre = viewer + rel;
	vec2 q = VERTEX.xy * stretch;
	float c = cos(turn), s = sin(turn);
	q = vec2(q.x * c - q.y * s, q.x * s + q.y * c) * size * (shown > 0.0 ? 1.0 : 0.0);
	POSITION = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(centre, 1.0) + vec4(q, 0.0, 0.0));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float a = 0.0, glow = 0.0;
	vec3 c = vec3(1.0);
	if (kind == LEAF) {
		a = smoothstep(0.0, 0.12, (1.0 - p.y * p.y) * 0.42 - abs(p.x));
		c = mix(vec3(0.16, 0.30, 0.05), vec3(0.62, 0.36, 0.05), rnd.w) * (abs(p.x) < 0.05 ? 0.7 : 1.0);
	} else if (kind == BUTTERFLY) {
		// Deux ailes hautes, deux ailes basses, un corps.
		vec2 w = vec2(abs(p.x), p.y);
		float up = length((w - vec2(0.5, -0.32)) / vec2(0.46, 0.44)), low = length((w - vec2(0.36, 0.38)) / vec2(0.32, 0.36)), wing = min(up, low);
		a = max(smoothstep(1.0, 0.88, wing), smoothstep(0.09, 0.05, w.x) * step(abs(p.y), 0.55));
		float dye = fract(rnd.y * 7.0 + rnd.x * 3.0);
		vec3 tint = dye < 0.33 ? vec3(0.62, 0.24, 0.04) : dye < 0.66 ? vec3(0.22, 0.33, 0.55) : vec3(0.75, 0.68, 0.42);
		c = w.x < 0.08 || wing > 0.78 ? vec3(0.03, 0.025, 0.02) : tint;
	} else if (kind == FIREFLY) {
		float d = length(p);
		glow = (pow(max(1.0 - d, 0.0), 3.0) * 0.5 + smoothstep(0.16, 0.08, d)) * beat;
		c = vec3(0.75, 1.0, 0.25);
	} else if (kind == SNOW) {
		a = smoothstep(1.0, 0.35, length(p)) * 0.9;
	} else if (kind == MOTE) {
		a = smoothstep(1.0, 0.0, length(p)) * 0.5;
		c = vec3(0.9, 0.75, 0.55);
	} else if (kind == SAND) {
		a = (1.0 - abs(p.x)) * smoothstep(1.0, 0.0, abs(p.y)) * 0.3;
		c = vec3(0.95, 0.78, 0.48);
	} else {
		// Silhouette en V, dont les ailes montent et descendent.
		float wing = abs(p.x), line = wing * (0.45 * beat + 0.12) * -1.0 + wing * wing * 0.25;
		a = smoothstep(0.11, 0.05, abs(p.y - line) + wing * 0.07) * step(wing, 0.95);
		a = max(a, smoothstep(0.16, 0.10, length(p * vec2(1.0, 0.8))));
		c = vec3(0.06, 0.07, 0.09);
	}
	a *= shown;
	ALBEDO = c * light * a + c * glow * shown;
	ALPHA = a;
}
