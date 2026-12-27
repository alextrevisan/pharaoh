shader_type canvas_item;
// The plaster around the frame of the map of cities, going on for as long as the window does. It repeats itself, and
// no margin of the picture is as wide as what repeats: the left one has its start, and the right one has the rest.

const int SIDE = 170;
const int LEFT = 110;
const int RIGHT = 850; // from a column of the plaster to the same one in the right margin

varying vec2 at;

void vertex() {
	at = VERTEX;
}

void fragment() {
	ivec2 cell = ivec2(floor(at)) % SIDE;
	COLOR = texelFetch(TEXTURE, ivec2(cell.x < LEFT ? cell.x : cell.x + RIGHT, cell.y), 0);
}
