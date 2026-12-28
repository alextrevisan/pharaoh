shader_type canvas_item;
// First pass of AMD FidelityFX Super Resolution 1.0 (EASU): enlarges a picture along its edges, without blurring them.
// After the algorithm of ffx_fsr1.h. Copyright (c) 2021 Advanced Micro Devices, Inc. MIT License: see NOTICE.md.

float brightness_of(vec3 colour) {
	return colour.g + 0.5 * (colour.r + colour.b);
}

// Which way the edge goes around one of the four nearest pixels, and how sharp it is.
void weigh(inout vec2 way, inout float edge, float weight, float up, float left, float middle, float right, float down) {
	vec2 slope = vec2(right - left, down - up);
	vec2 most = max(max(abs(vec2(right, down) - middle), abs(middle - vec2(left, up))), vec2(1.0 / 32768.0));
	vec2 sharp = clamp(abs(slope) / most, 0.0, 1.0);
	way += slope * weight;
	edge += dot(sharp, sharp) * weight;
}

void add(inout vec3 sum, inout float total, vec2 offset, vec2 way, vec2 size, float lobe, float limit, vec3 colour) {
	vec2 at = vec2(dot(offset, way), dot(offset, vec2(-way.y, way.x))) * size;
	float far = min(dot(at, at), limit);
	float base = 2.0 / 5.0 * far - 1.0;
	float window = lobe * far - 1.0;
	float weight = (25.0 / 16.0 * base * base - (25.0 / 16.0 - 1.0)) * window * window;
	sum += colour * weight;
	total += weight;
}

void fragment() {
	vec2 pixel = TEXTURE_PIXEL_SIZE;
	vec2 at = UV / pixel - 0.5;
	vec2 cell = floor(at);
	vec2 p = at - cell;
	vec2 origin = (cell + 0.5) * pixel;

	//     b c
	//   e f g h
	//   i j k l
	//     n o
	vec3 b = textureLod(TEXTURE, origin + vec2(0.0, -1.0) * pixel, 0.0).rgb;
	vec3 c = textureLod(TEXTURE, origin + vec2(1.0, -1.0) * pixel, 0.0).rgb;
	vec3 e = textureLod(TEXTURE, origin + vec2(-1.0, 0.0) * pixel, 0.0).rgb;
	vec3 f = textureLod(TEXTURE, origin, 0.0).rgb;
	vec3 g = textureLod(TEXTURE, origin + vec2(1.0, 0.0) * pixel, 0.0).rgb;
	vec3 h = textureLod(TEXTURE, origin + vec2(2.0, 0.0) * pixel, 0.0).rgb;
	vec3 i = textureLod(TEXTURE, origin + vec2(-1.0, 1.0) * pixel, 0.0).rgb;
	vec3 j = textureLod(TEXTURE, origin + vec2(0.0, 1.0) * pixel, 0.0).rgb;
	vec3 k = textureLod(TEXTURE, origin + vec2(1.0, 1.0) * pixel, 0.0).rgb;
	vec3 l = textureLod(TEXTURE, origin + vec2(2.0, 1.0) * pixel, 0.0).rgb;
	vec3 n = textureLod(TEXTURE, origin + vec2(0.0, 2.0) * pixel, 0.0).rgb;
	vec3 o = textureLod(TEXTURE, origin + vec2(1.0, 2.0) * pixel, 0.0).rgb;

	float bl = brightness_of(b), cl = brightness_of(c), el = brightness_of(e), fl = brightness_of(f);
	float gl = brightness_of(g), hl = brightness_of(h), il = brightness_of(i), jl = brightness_of(j);
	float kl = brightness_of(k), ll = brightness_of(l), nl = brightness_of(n), ol = brightness_of(o);

	vec2 way = vec2(0.0);
	float edge = 0.0;
	weigh(way, edge, (1.0 - p.x) * (1.0 - p.y), bl, el, fl, gl, jl);
	weigh(way, edge, p.x * (1.0 - p.y), cl, fl, gl, hl, kl);
	weigh(way, edge, (1.0 - p.x) * p.y, fl, il, jl, kl, nl);
	weigh(way, edge, p.x * p.y, gl, jl, kl, ll, ol);

	float strength = dot(way, way);
	way = strength < 1.0 / 32768.0 ? vec2(1.0, 0.0) : way / sqrt(strength);
	edge = edge * edge * 0.25;
	float stretch = 1.0 / max(abs(way.x), abs(way.y));
	vec2 size = vec2(1.0 + (stretch - 1.0) * edge, 1.0 - 0.5 * edge);
	float lobe = 0.5 + (0.25 - 0.04 - 0.5) * edge;
	float limit = 1.0 / lobe;

	vec3 sum = vec3(0.0);
	float total = 0.0;
	add(sum, total, vec2(0.0, -1.0) - p, way, size, lobe, limit, b);
	add(sum, total, vec2(1.0, -1.0) - p, way, size, lobe, limit, c);
	add(sum, total, vec2(-1.0, 0.0) - p, way, size, lobe, limit, e);
	add(sum, total, -p, way, size, lobe, limit, f);
	add(sum, total, vec2(1.0, 0.0) - p, way, size, lobe, limit, g);
	add(sum, total, vec2(2.0, 0.0) - p, way, size, lobe, limit, h);
	add(sum, total, vec2(-1.0, 1.0) - p, way, size, lobe, limit, i);
	add(sum, total, vec2(0.0, 1.0) - p, way, size, lobe, limit, j);
	add(sum, total, vec2(1.0, 1.0) - p, way, size, lobe, limit, k);
	add(sum, total, vec2(2.0, 1.0) - p, way, size, lobe, limit, l);
	add(sum, total, vec2(0.0, 2.0) - p, way, size, lobe, limit, n);
	add(sum, total, vec2(1.0, 2.0) - p, way, size, lobe, limit, o);

	// Nothing brighter or darker than the four nearest, or the edges would have halos.
	COLOR = vec4(clamp(sum / total, min(min(f, g), min(j, k)), max(max(f, g), max(j, k))), 1.0);
}
