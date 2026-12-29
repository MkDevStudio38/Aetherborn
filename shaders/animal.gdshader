shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_back;
#define RICH
#else
render_mode cull_back, diffuse_lambert, ambient_light_disabled;
#endif
// Animaux d'une seule pièce (tools/animaux.py). Chaque sommet connaît son membre (UV2) : tout bouge ici, sans squelette.
#include "res://shaders/wind.gdshaderinc"

#include "res://shaders/relief.gdshaderinc"
uniform sampler2D coat : filter_linear_mipmap, repeat_enable;    // R poil, G toison, B plumes, A taches
uniform vec3 fur_kind = vec3(1.0, 0.0, 0.0);
uniform float fur_scale = 2.0;
uniform float patches = 0.0;                                      // part des taches, 0 = aucune
uniform vec3 patch_tone : source_color = vec3(0.1);
uniform vec3 tint : source_color = vec3(1.0);
uniform float seed = 0.0;
// Articulations, hauteur puis profondeur.
uniform vec2 neck; uniform vec2 hip_front; uniform vec2 hip_back; uniform vec2 knee_front; uniform vec2 knee_back; uniform vec2 tail_root;
uniform float shed = 0.0;                                         // épaisseur retirée par la tonte
uniform float gallop = 0.0;                                       // 1 = les jambes vont par paires (Tonnerre)
uniform float hops = 0.0;                                         // 1 = bondit (lapin)
// Pose, réglée à chaque image.
uniform float phase = 0.0; uniform float stride = 0.0; uniform float bow = 0.0; uniform float look = 0.0; uniform float flap = 0.0; uniform float young = 0.0;
// Bêtes hostiles (tools/monstres.py) : hanches des quatre paires de pattes, mâchoire, goitre, dard, pinces.
uniform vec3 hips[4]; uniform vec2 jaw;
uniform float frost = 0.0;                                        // 1 = pelage blanc
uniform float gape = 0.0; uniform float puff = 0.0; uniform float sting = 0.0; uniform float rear = 0.0;
global uniform vec3 ambient_sky;

varying vec3 ambient; varying vec3 rest; varying vec3 side; varying float sun;

vec2 turn(vec2 yz, float a) { float c = cos(a), s = sin(a); return vec2(yz.x * c - yz.y * s, yz.x * s + yz.y * c); }

void vertex() {
	int limb = int(round(UV2.x * 8.0));
	float w = UV2.y;
	vec3 p = VERTEX, n = NORMAL;
	if (limb == 16) {
		// La mâchoire s'ouvre, puis suit la tête.
		p.yz = turn(p.yz - jaw, -gape) + jaw; n.yz = turn(n.yz, -gape);
		limb = 1;
	}
	rest = p;
	side = abs(n);
	p -= n * shed * COLOR.a;
	float beat = sin(phase * 2.0) * stride;
	if (limb == 1) {
		// La tête plonge vers l'herbe, regarde de côté, et hoche en marchant.
		float a = -w * (bow + beat * 0.10), b = w * look;
		if (young > 0.0) p = mix(p, vec3(0.0, neck) + (p - vec3(0.0, neck)) * (1.0 + 0.22 * young), w);
		p.yz = turn(p.yz - neck, a) + neck; n.yz = turn(n.yz, a);
		p.xz = turn(vec2(p.x, p.z - neck.y), b) + vec2(0.0, neck.y); n.xz = turn(n.xz, b);
	} else if (limb >= 2 && limb <= 5) {
		bool front = limb < 4;
		vec2 hip = front ? hip_front : hip_back, knee = front ? knee_front : knee_back;
		float step_ = limb == 2 ? 0.0 : limb == 3 ? mix(3.1416, 0.75, gallop) : limb == 4 ? mix(4.2, 2.7, gallop) : mix(1.06, 3.4, gallop);
		float t = phase + mix(step_, front ? 0.0 : 2.4, hops);
		float swing = sin(t) * stride * 0.55, fold = max(0.0, cos(t)) * stride * 1.05 * smoothstep(knee.x + 0.08 * hip.x, knee.x - 0.12 * hip.x, p.y);
		float f = front ? -fold : fold * 0.8;
		p.yz = turn(p.yz - knee, f) + knee; n.yz = turn(n.yz, f);
		p.yz = turn(p.yz - hip, swing * w) + hip; n.yz = turn(n.yz, swing * w);
	} else if (limb == 6) {
		float back = -sting * w;
		p.yz = turn(p.yz - tail_root, back) + tail_root; n.yz = turn(n.yz, back);
		float a = w * (sin(TIME * 1.4 + seed * 9.0) * 0.18 + beat * 0.15);
		p.xy = turn(vec2(p.x, p.y - tail_root.x), a) + vec2(0.0, tail_root.x);
	} else if (limb == 7) {
		float a = flap * (0.75 + 0.75 * sin(TIME * 34.0)) * w * sign(p.x);
		p.xy = turn(vec2(p.x, p.y - tail_root.x), a) + vec2(0.0, tail_root.x);
	}
	else if (limb >= 8 && limb <= 15) {
		// Huit pattes : quatre au sol pendant que les quatre autres avancent.
		int pair = (limb - 8) / 2, right = (limb - 8) % 2;
		float s = right == 1 ? 1.0 : -1.0, t = phase + float((pair + right) % 2) * 3.1416 + float(pair) * 0.35;
		float sweep = sin(t) * stride * 0.34 * s, lift = max(0.0, cos(t)) * stride * 0.26 + (pair == 0 ? rear * (0.62 + 0.10 * sin(TIME * 9.0 + s)) : 0.0);
		vec3 hip = hips[pair] * vec3(s, 1.0, 1.0);
		p -= hip;
		p.xy = turn(p.xy, lift * s); n.xy = turn(n.xy, lift * s);
		p.xz = turn(p.xz, sweep); n.xz = turn(n.xz, sweep);
		p += hip;
	} else if (limb == 17) {
		p += n * w * (puff * 0.13 + 0.012 * sin(TIME * 6.0 + seed * 5.0));
	} else if (limb >= 18) {
		// Les pinces s'écartent pendant l'élan et se referment sur le coup.
		float s = limb == 19 ? 1.0 : -1.0, a = (rear * 0.45 + 0.05 * sin(TIME * 1.7 + s)) * s;
		vec2 at = hips[0].xz * vec2(s, 1.0) + vec2(0.0, -0.12);
		p.xz = turn(p.xz - at, a) + at; n.xz = turn(n.xz, a);
	}
	// Respiration, balancement du pas, bond.
	if (limb == 0) p.x *= 1.0 + 0.012 * sin(TIME * 1.9 + seed * 7.0);
	p.y += abs(sin(phase)) * stride * (0.03 + 0.55 * hops) * hip_back.x;
	if (hops > 0.0) p.yz = turn(p.yz - hip_back, cos(phase) * stride * 0.30 * hops) + hip_back;
	VERTEX = p;
	NORMAL = n;
	vec3 wn = normalize(mat3(MODEL_MATRIX) * n);
	ambient = ambient_sky * mix(vec3(0.60, 0.56, 0.45), vec3(1.05), wn.y * 0.5 + 0.5);
	sun = sunlit(MODEL_MATRIX[3].xz, TIME);
}

void fragment() {
	// Motif projeté selon la face : les poils filent vers l'arrière, et vers le bas de face.
	vec3 k = pow(side, vec3(3.0));
	k /= k.x + k.y + k.z;
	float g = dot(texture(coat, rest.yz * fur_scale).rgb, fur_kind) * k.x + dot(texture(coat, rest.xz * fur_scale).rgb, fur_kind) * k.y + dot(texture(coat, rest.xy * fur_scale).rgb, fur_kind) * k.z;
	vec3 c = COLOR.rgb;
	if (patches > 0.0) {
		vec2 at = vec2(rest.z * 0.27 + seed, rest.y * 0.24 + rest.x * 0.17 + seed * 3.7);
		c = mix(c, patch_tone * (0.45 + 0.55 * dot(c, vec3(0.45))), smoothstep(-0.03, 0.03, texture(coat, at).a - 1.0 + patches) * COLOR.a);
	}
	c *= tint;
	c = mix(c, vec3(0.62, 0.70, 0.80) * (0.35 + 1.1 * dot(c, vec3(0.8))), frost * step(0.5, UV.x));
	c *= mix(1.0, 0.38 + g * 1.22, UV.x);
#ifdef RICH
	c = real(c);
	ALBEDO = c;
	ROUGHNESS = mix(0.85, 0.3, min(UV.y, 1.0));
	SPECULAR = mix(0.2, 0.5, min(UV.y, 1.0));
	RIM = 0.35 * UV.x; RIM_TINT = 0.7;
	if (UV.y > 1.5) EMISSION = mix(COLOR.rgb, vec3(0.15, 0.55, 1.0), frost) * 3.5;
#else
	ALBEDO = c;
	ROUGHNESS = min(UV.y, 1.0);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	EMISSION = c * ambient * (1.0 + rim * 0.9 * UV.x) + ambient * UV.y * UV.y * 0.10 * smoothstep(0.2, 1.0, NORMAL.y);
	if (UV.y > 1.5) EMISSION = mix(COLOR.rgb, vec3(0.15, 0.55, 1.0), frost) * 2.2;                   // yeux qui luisent
#endif
}

#ifndef RICH
void light() {
	float n = clamp(dot(NORMAL, LIGHT) * 0.82 + 0.18, 0.0, 1.0);
	if (LIGHT_IS_DIRECTIONAL) n *= sun;
	DIFFUSE_LIGHT += n * ATTENUATION * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), 40.0) * ROUGHNESS * ROUGHNESS * 0.8 * ATTENUATION * LIGHT_COLOR;
}

#endif
