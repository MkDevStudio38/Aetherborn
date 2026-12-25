shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;
// Voile magique tendu dans une arche.

uniform vec3 tint : source_color = vec3(0.4, 0.7, 1.0);

float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); }
float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p), a = atan(p.y, p.x);
	// Spirale lente ; le sinus de l'angle évite la couture à l'arrière.
	vec2 q = vec2(cos(a + r * 3.0 - TIME * 0.5), sin(a + r * 3.0 - TIME * 0.5)) * (r * 2.4 + 0.6);
	float n = noise2(q * 2.0 + TIME * 0.25) * 0.6 + noise2(q * 4.6 - TIME * 0.4) * 0.4;
	float veins = smoothstep(0.42, 0.75, n);
	ALBEDO = tint * (0.10 + 0.95 * veins + 0.35 * smoothstep(0.5, 1.0, r)) + vec3(0.5) * smoothstep(0.7, 0.95, n);
	ALPHA = 0.94;
}
