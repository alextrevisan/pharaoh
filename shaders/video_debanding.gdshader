shader_type canvas_item;
// Smooths the bands of colour that compression leaves in the skies and sands of the videos. It keeps edges and
// texture, and its noise is never the same twice, or it would look like dirt on the glass.

uniform float threshold : hint_range(0.0, 0.1) = 0.035; // steps of colour larger than this are not bands
uniform float reach : hint_range(1.0, 64.0) = 12.0; // in pixels of the video
uniform float grain : hint_range(0.0, 4.0) = 1.0; // in levels of colour

float noise_at(vec2 at) {
	return fract(52.9829189 * fract(dot(at, vec2(0.06711056, 0.00583715))));
}

void fragment() {
	vec2 at = FRAGCOORD.xy + 5.588238 * mod(floor(TIME * 60.0), 64.0);
	vec3 colour = textureLod(TEXTURE, UV, 0.0).rgb;
	for (int i = 1; i <= 3; i++) {
		float angle = noise_at(at + float(i) * 17.0) * TAU;
		vec2 way = vec2(cos(angle), sin(angle)) * (noise_at(at + float(i) * 47.0) + 0.1) * reach * float(i);
		vec2 across = vec2(-way.y, way.x);
		vec3 a = textureLod(TEXTURE, UV + way * TEXTURE_PIXEL_SIZE, 0.0).rgb;
		vec3 b = textureLod(TEXTURE, UV - way * TEXTURE_PIXEL_SIZE, 0.0).rgb;
		vec3 c = textureLod(TEXTURE, UV + across * TEXTURE_PIXEL_SIZE, 0.0).rgb;
		vec3 d = textureLod(TEXTURE, UV - across * TEXTURE_PIXEL_SIZE, 0.0).rgb;
		// All of them have to be of the same surface.
		vec3 farthest = max(max(abs(a - colour), abs(b - colour)), max(abs(c - colour), abs(d - colour)));
		colour = mix(colour, (a + b + c + d) * 0.25, 1.0 - smoothstep(threshold * 0.5, threshold, max(farthest.r, max(farthest.g, farthest.b))));
	}
	COLOR = vec4(colour + (noise_at(at) - 0.5) * grain / 255.0, 1.0);
}
