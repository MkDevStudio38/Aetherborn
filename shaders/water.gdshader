shader_type spatial;
#if CURRENT_RENDERER == RENDERER_FORWARD_PLUS
render_mode cull_disabled, diffuse_burley;
#define RICH
#else
render_mode cull_disabled, diffuse_lambert, shadows_disabled, ambient_light_disabled;
#endif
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

#ifdef RICH
uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap, repeat_disable;
uniform sampler2D depths : hint_depth_texture, filter_nearest, repeat_disable;

vec3 view_at(vec2 uv, mat4 inv) {
	vec4 q = inv * vec4(uv * 2.0 - 1.0, textureLod(depths, uv, 0.0).r, 1.0);
	return q.xyz / q.w;
}

void fragment() {
	vec2 a = wp.xz * 0.11 + vec2(TIME * 0.018, TIME * 0.011), b = wp.zx * 0.067 - vec2(TIME * 0.013, -TIME * 0.016);
	vec3 r = texture(ripples, a).rgb + texture(ripples, b).rgb - 1.0;
	vec3 r2 = texture(ripples, a * 3.7 + r.xy * 0.03).rgb - 0.5;
	float calm = 1.0 / (1.0 + length(VERTEX) * 0.012);
	vec3 up = normalize(vec3(-(r.x + r2.x * 0.7) * 0.22 * calm, 1.0, -(r.y + r2.y * 0.7) * 0.22 * calm));
	NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
	// Le fond se voit à travers l'eau, déplacé par les vagues, puis s'éteint avec l'épaisseur traversée.
	vec2 bent = SCREEN_UV + up.xz * 0.12 * clamp(2.0 / -VERTEX.z * 4.0, 0.05, 0.6);
	vec3 floor_ = view_at(bent, INV_PROJECTION_MATRIX);
	if (floor_.z > VERTEX.z) { bent = SCREEN_UV; floor_ = view_at(bent, INV_PROJECTION_MATRIX); }
	float thick = max(0.0, distance(floor_, VERTEX));
	vec3 seen = textureLod(screen, bent, 0.0).rgb * exp(-thick * vec3(0.62, 0.20, 0.17));
	vec3 body = vec3(0.012, 0.055, 0.058) * (1.0 - exp(-thick * 0.35));
	// Reflets du décor : on suit le rayon réfléchi dans l'image.
	vec3 ray = reflect(-VIEW, normalize(mix(normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz), NORMAL, 0.7)));
	float fresnel = 0.02 + 0.98 * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 5.0);
	vec4 mirror = vec4(0.0);
	float stride = 0.35;
	vec3 q = VERTEX;
	for (int i = 0; i < 40; i++) {
		q += ray * stride;
		stride *= 1.14;
		vec4 c = PROJECTION_MATRIX * vec4(q, 1.0);
		vec2 uv = c.xy / c.w * 0.5 + 0.5;
		if (c.w <= 0.0 || uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) break;
		float gap = view_at(uv, INV_PROJECTION_MATRIX).z - q.z;
		if (gap > 0.0 && gap < stride * 2.5 + 0.5) {
			vec2 edge = smoothstep(vec2(0.0), vec2(0.12), uv) * smoothstep(vec2(0.0), vec2(0.12), 1.0 - uv);
			mirror = vec4(textureLod(screen, uv, 1.0).rgb, edge.x * edge.y);
			break;
		}
	}
	float lap = 0.5 + 0.5 * sin(thick * 9.0 - TIME * 1.4 + r.z * 4.0);
	float foam = smoothstep(0.42 + 0.3 * r2.z, 0.0, thick) * (0.45 + 0.55 * lap) * smoothstep(-0.25, 0.35, r2.x + r.z);
	ALBEDO = vec3(0.85) * foam;
	ROUGHNESS = mix(0.06, 0.8, foam);
	SPECULAR = 0.5 * (1.0 - mirror.a);
	EMISSION = (mix(seen + body, mirror.rgb, fresnel * mirror.a) * (1.0 - fresnel * (1.0 - mirror.a))) * (1.0 - foam);
	ALPHA = smoothstep(0.0, 0.06, thick);
}
#else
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
#endif
