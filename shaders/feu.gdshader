shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
// Flamme animée, toujours face à la caméra. INSTANCE_CUSTOM.x : décalage, COLOR : teinte.

uniform vec4 tint : source_color = vec4(1.0);

varying float phase;

float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); }
float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	phase = fract(origin.x * 0.37 + origin.z * 0.73) * 40.0;
	// Tourne autour de la verticale seulement : une flamme monte toujours.
	vec3 right = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
	float sx = length(MODEL_MATRIX[0].xyz), sy = length(MODEL_MATRIX[1].xyz);
	vec3 world = origin + right * VERTEX.x * sx + vec3(0.0, VERTEX.y * sy, 0.0);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
}

void fragment() {
	float h = 1.0 - UV.y;
	float t = TIME * 1.9 + phase;
	float sway = (noise2(vec2(h * 2.2 - t, phase)) - 0.5) * 0.55 * h;
	float x = (UV.x - 0.5 + sway) * 2.0;
	float lick = noise2(vec2(x * 2.2 + phase, h * 3.0 - t * 1.7));
	float body = 1.0 - smoothstep(0.0, 1.0, abs(x) / max(0.02, 1.25 * sqrt(max(h, 0.0) * 2.6) * (1.0 - h) + 0.02));
	float shape = smoothstep(0.12, 0.6, body * (0.55 + lick * 0.9) * smoothstep(0.0, 0.12, h));
	float core = smoothstep(0.35, 1.0, body) * (1.0 - h * 0.8);
	ALBEDO = mix(COLOR.rgb * tint.rgb, vec3(1.0, 0.95, 0.8), core * 0.6) * shape * 1.25;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
	ALBEDO = pow(max(ALBEDO, vec3(0.0)), vec3(2.8)) * 1.15;           // additionnée en lumière réelle, la flamme pâlirait
#endif
	ALPHA = shape;
}
