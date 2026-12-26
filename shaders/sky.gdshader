shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, fog_disabled, shadows_disabled;
// Dôme de ciel : dégradé, soleil, lune, étoiles et deux couches de nuages lues dans une texture de vapeur.

uniform vec3 top : source_color = vec3(0.3, 0.55, 0.85);
uniform vec3 horizon : source_color = vec3(0.75, 0.85, 0.9);
uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
uniform float night = 0.0;
uniform vec3 lit : source_color = vec3(1.0);
uniform sampler2D vapour : repeat_enable, filter_linear_mipmap;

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
	if (d.y > 0.015) {
		// Plafond de nuages plat, vu en perspective et légèrement courbé pour que l'horizon ne se tasse pas.
		vec2 p = d.xz / (d.y + 0.16);
		vec2 wind = vec2(TIME * 0.0016, TIME * 0.0004);
		float veil = texture(vapour, p * vec2(0.10, 0.045) + wind * 1.6).g;
		c = mix(c, mix(horizon, lit, 0.7), smoothstep(0.50, 0.95, veil) * 0.42 * smoothstep(0.02, 0.3, d.y));
		vec2 q = p * 0.115 + wind;
		float body = texture(vapour, q).r;
		float edge = texture(vapour, q * 3.7 - wind).b;
		float dens = body + (edge - 0.5) * 0.24;
		float cover = smoothstep(0.52, 0.70, dens);
		if (cover > 0.0) {
			// Épaisseur en direction du soleil : bord clair, ventre gris.
			float ahead = texture(vapour, q + normalize(sun_dir.xz + vec2(0.001)) * 0.022).r + (edge - 0.5) * 0.16;
			float light = clamp(0.62 + (dens - ahead) * 3.2 - smoothstep(0.62, 0.95, dens) * 0.42, 0.0, 1.0);
			vec3 cloud = mix(mix(horizon, top, 0.35) * 0.72, lit, light);
			cloud += lit * pow(max(s, 0.0), 12.0) * (1.0 - cover) * 0.5 * (1.0 - night);
			c = mix(c, mix(horizon, cloud, smoothstep(0.015, 0.22, d.y)), cover * smoothstep(0.015, 0.12, d.y) * 0.95);
		}
	}
	ALBEDO = c;
}
