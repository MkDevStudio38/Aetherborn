shader_type canvas_item;
// Un souvenir : couleurs passées, teintées par l'élément, et bords mangés par la brume.

uniform vec3 tint : source_color = vec3(1.0);
uniform vec3 mist : source_color = vec3(0.07, 0.09, 0.11);
uniform float clarity = 1.0;                  // 0 : tout est brume

float grain(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

void fragment() {
	vec3 c = texture(TEXTURE, UV).rgb;
	float grey = dot(c, vec3(0.3, 0.59, 0.11));
	c = mix(mix(c, vec3(grey), 0.35), grey * tint * 1.5, 0.22);
	c += (grain(UV * 900.0 + fract(TIME)) - 0.5) * 0.025;
	vec2 d = (UV - 0.5) * vec2(1.75, 1.9);
	float wave = 0.05 * sin(atan(d.y, d.x) * 5.0 + TIME * 0.5) + 0.03 * sin(atan(d.y, d.x) * 9.0 - TIME * 0.8);
	float open = 1.0 - smoothstep(0.55 + wave, 1.0 + wave, length(d) + (1.0 - clarity) * 1.1);
	open *= 1.0 - 0.72 * smoothstep(0.66, 0.86, UV.y);      // les phrases se lisent sur un fond sombre
	COLOR = vec4(mix(mist, c, open), 1.0);
}
