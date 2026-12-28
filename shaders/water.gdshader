shader_type spatial;
render_mode cull_disabled, diffuse_lambert, shadows_disabled, ambient_light_disabled;
// COLOR.r = profondeur (0 au bord, 1 au large).

uniform sampler2D ripples : filter_linear_mipmap, repeat_enable;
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
	vec3 shallow = vec3(0.10, 0.27, 0.25), deep = vec3(0.012, 0.055, 0.09);
	vec3 c = mix(shallow, deep, smoothstep(0.0, 0.85, depth));
	// Deux nappes de vaguelettes qui se croisent.
	vec3 r = texture(ripples, wp.xz * 0.11 + vec2(TIME * 0.018, TIME * 0.011)).rgb + texture(ripples, wp.zx * 0.067 - vec2(TIME * 0.013, -TIME * 0.016)).rgb - 1.0;
	vec3 up = normalize(vec3(-r.x * 0.9, 1.0, -r.y * 0.9));
	vec3 view = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);
	c *= 1.0 + r.z * 0.35;
	float mirror = pow(1.0 - clamp(abs(dot(view, up)), 0.0, 1.0), 3.0);
	NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
	// Le bord bouge avec les vagues sans jamais passer sous 0.02 : l'écume gagnerait alors le large.
	float foam = smoothstep(max(0.02, 0.075 + 0.02 * wave(wp.xz * 2.5) + r.z * 0.05), 0.015, depth);
	c = mix(c, vec3(0.86, 0.95, 0.95), foam * 0.75);
	ALBEDO = c * (1.0 - mirror * 0.7);
	EMISSION = c * ambient_sky * (1.0 - mirror * 0.7) + sky_horizon * mirror * 0.62;
	ALPHA = clamp(mix(0.55, 0.93, smoothstep(0.0, 0.5, depth)) + mirror * 0.3 + foam * 0.2, 0.0, 1.0);
}

void light() {
	DIFFUSE_LIGHT += clamp(dot(NORMAL, LIGHT), 0.0, 1.0) * ATTENUATION * LIGHT_COLOR / PI;
	// Éclat du soleil sur les crêtes.
	SPECULAR_LIGHT += pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), 220.0) * LIGHT_COLOR * ATTENUATION * 0.8;
}
