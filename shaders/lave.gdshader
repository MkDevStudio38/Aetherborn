shader_type spatial;
render_mode unshaded, shadows_disabled;
// La lave du volcan : une croûte sombre qui dérive, et des veines de feu entre les plaques.

varying vec3 wp;

float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); }
float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 p = wp.xz * 0.16 + vec2(TIME * 0.02, TIME * 0.013);
	p += vec2(noise2(wp.xz * 0.21 + TIME * 0.05), noise2(wp.zx * 0.23 - TIME * 0.04)) * 1.3;
	float crust = noise2(p) * 0.65 + noise2(p * 2.7 + 7.0) * 0.35;
	float vein = 1.0 - smoothstep(0.0, 0.17, abs(crust - 0.5));
	vec3 c = mix(vec3(0.13, 0.028, 0.012), vec3(0.85, 0.16, 0.02), smoothstep(0.35, 0.75, crust) * 0.55);
	c = mix(c, vec3(1.0, 0.56, 0.13), vein * (0.75 + 0.25 * sin(TIME * 1.3 + wp.x * 0.3)));
	ALBEDO = c;
}
