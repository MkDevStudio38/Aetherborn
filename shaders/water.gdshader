shader_type spatial;
render_mode cull_disabled, specular_disabled, diffuse_lambert, shadows_disabled, ambient_light_disabled;
// COLOR.r = profondeur (0 au bord, 1 au large).

global uniform vec3 ambient_sky;
global uniform vec3 sky_horizon;

varying vec3 wp;
varying float depth;

float wave(vec2 p) {
	return sin(p.x * 0.35 + TIME * 1.1) + sin(p.y * 0.42 - TIME * 0.9) + sin((p.x + p.y) * 0.21 + TIME * 0.6);
}

void vertex() {
	depth = COLOR.r;
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX.y += wave(wp.xz) * 0.035;
}

void fragment() {
	vec3 shallow = vec3(0.10, 0.52, 0.52), deep = vec3(0.01, 0.10, 0.22);
	vec3 c = mix(shallow, deep, smoothstep(0.0, 0.85, depth));
	// Petites facettes scintillantes, à la manière du terrain.
	vec2 cell = floor(wp.xz * 1.4 + vec2(sin(TIME * 0.5 + wp.z * 0.5), cos(TIME * 0.4 + wp.x * 0.5)) * 0.6);
	float glint = fract(sin(dot(cell, vec2(12.99, 78.23))) * 43758.5);
	c += sky_horizon * step(0.93, fract(glint + TIME * 0.07)) * 0.14;
	float facing = abs(dot(normalize(VIEW), normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz)));
	float mirror = pow(1.0 - facing, 3.0);
	float foam = smoothstep(0.075 + 0.02 * wave(wp.xz * 2.5), 0.015, depth);
	c = mix(c, vec3(0.86, 0.95, 0.95), foam * 0.75);
	ALBEDO = c * (1.0 - mirror * 0.7);
	EMISSION = c * ambient_sky * (1.0 - mirror * 0.7) + sky_horizon * mirror * 0.4;
	ALPHA = clamp(mix(0.55, 0.93, smoothstep(0.0, 0.5, depth)) + mirror * 0.3 + foam * 0.2, 0.0, 1.0);
}
