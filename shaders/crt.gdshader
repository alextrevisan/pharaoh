shader_type canvas_item;
// Shows what is below as an old monitor would: lines, coloured phosphors, a soft glow and darker corners.

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;

uniform float line_depth : hint_range(0.0, 1.0) = 0.4;
uniform float mask_depth : hint_range(0.0, 1.0) = 0.18;
uniform float glow : hint_range(0.0, 1.0) = 0.08;
uniform float softness : hint_range(0.0, 1.0) = 0.35; // how much of the pixels at the sides each one takes
uniform float corner_shade : hint_range(0.0, 1.0) = 0.25;
uniform float brightness : hint_range(1.0, 2.0) = 1.2; // makes up for what the lines and the mask take
uniform float saturation : hint_range(0.0, 2.0) = 1.2; // over 1 makes up for the colour that the mask and the glow take
uniform float least_height = 480.0; // lines of the original screen, as far as whole pixels allow

vec3 at(vec2 uv, float level) {
	return textureLod(screen, uv, level).rgb;
}

void fragment() {
	vec2 uv = SCREEN_UV;

	vec2 side = vec2(SCREEN_PIXEL_SIZE.x, 0.0);
	vec3 colour = mix(at(uv, 0.0), (at(uv - side, 0.0) + at(uv + side, 0.0)) * 0.5, softness * 0.5);
	colour += at(uv, 3.0) * glow;

	// Lines of a whole number of pixels, so that they are all alike. Bright ones are wider.
	float height = max(2.0, round(1.0 / SCREEN_PIXEL_SIZE.y / least_height));
	float in_line = (mod(floor(FRAGCOORD.y), height) + 0.5) / height;
	float light = dot(colour, vec3(0.299, 0.587, 0.114));
	colour *= 1.0 - line_depth * (1.0 - 0.5 * clamp(light, 0.0, 1.0)) * step(0.5, in_line);

	int phosphor = int(mod(FRAGCOORD.x, 3.0));
	vec3 mask = vec3(1.0 - mask_depth);
	mask[phosphor] = 1.0;
	colour *= mask * brightness;

	float grey = dot(colour, vec3(0.299, 0.587, 0.114));
	colour = max(mix(vec3(grey), colour, saturation), vec3(0.0));

	vec2 from_middle = uv * 2.0 - 1.0;
	vec2 edge = 1.0 - from_middle * from_middle;
	colour *= mix(1.0, pow(clamp(edge.x * edge.y, 0.0, 1.0), 0.25), corner_shade);
	COLOR = vec4(colour, 1.0);
}
