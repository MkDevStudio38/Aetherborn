shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled, shadows_disabled;
// Dôme de ciel très léger : dégradé, soleil, lune et étoiles.

uniform vec3 top : source_color = vec3(0.3, 0.55, 0.85);
uniform vec3 horizon : source_color = vec3(0.75, 0.85, 0.9);
uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
uniform float night = 0.0;

varying vec3 dir;

void vertex() {
	dir = VERTEX;
	// Collé au plan le plus lointain, après le décor opaque et avant les nuages et l’eau : seuls les pixels de ciel visibles sont calculés.
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	POSITION.z = -POSITION.w * 0.99999;
}

float hash(vec3 p) { return fract(sin(dot(p, vec3(12.9, 78.2, 37.7))) * 4375.5); }

void fragment() {
	vec3 d = normalize(dir);
	vec3 c = mix(horizon, top, pow(clamp(d.y, 0.0, 1.0), 0.55));
	float s = dot(d, sun_dir);
	c += vec3(1.0, 0.8, 0.5) * (smoothstep(0.9985, 0.999, s) * 1.5 + pow(max(s, 0.0), 60.0) * 0.25) * (1.0 - night);
	c += vec3(0.8, 0.87, 1.0) * smoothstep(0.9989, 0.9992, -s) * night;
	vec3 cell = floor(d * 90.0);
	float star = step(0.9965, hash(cell)) * smoothstep(0.35, 0.1, length(fract(d * 90.0) - 0.5));
	c += vec3(star * night * smoothstep(0.02, 0.25, d.y));
	ALBEDO = c;
}
