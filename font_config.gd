extends Node2D

const CHARSET := "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890!\"%*()-+=:;'?\\/,._äáàâëéèêïíìîöóòôüúùûçñæßÄÉÜÑÆŒœÁÂÀÊÈÍÎÌÓÔÒÖÚÛÙ¡¿^°ÅØåø"
@onready var label:= $Label
func _ready():
	var font := load_bitmap_font()

	label.add_theme_font_override(&"font", font)
	label.add_theme_font_size_override(&"font_size", 16)
	label.text = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890!\"%*()-+=:;'?\\/,._äáàâëéèêïíìîöóòôüúùûçñæßÄÉÜÑÆŒœÁÂÀÊÈÍÎÌÓÔÒÖÚÛÙ¡¿^°ÅØåø"

func draw_debug_glyph(image: Image, rect: Rect2, pos:int):
	var tex := ImageTexture.create_from_image(image)
	var tr1 := TextureRect.new()
	tr1.texture = tex
	tr1.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	tr1.custom_minimum_size = Vector2(rect.size.x * 2, rect.size.y * 2)
	tr1.position = Vector2(pos, 1)
	
	# ✅ recorta só a região do glifo
	tr1.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	tr1.use_parent_material = false
	
	# TextureRect não tem region nativo — usa AtlasTexture
	var atlas := AtlasTexture.new()
	atlas.atlas = tex
	atlas.region = rect
	tr1.texture = atlas
	
	add_child(tr1)
# =========================
# FONT LOADER
# =========================

func load_bitmap_font() -> FontFile:
	var texture: CompressedTexture2D# = preload('res://Assets/Fonts/font_texture_3.png')
	var image: Image = texture.get_image()
	image.convert(Image.FORMAT_RGBA8)
	
	var img_w := image.get_width()
	var img_h := image.get_height()
	var glyph_rects := _detect_glyphs(image)
	var count :int= min(glyph_rects.size(), CHARSET.length())
	
	# salva em user:// (pasta de dados do app, não do projeto)
	image.save_png("user://font.png")
	
	var lines := PackedStringArray()
	lines.append('info face="custom" size=16 bold=0 italic=0 charset="" unicode=1 stretchH=100 smooth=1 aa=1 padding=0,0,0,0 spacing=1,1')
	lines.append('common lineHeight=20 base=16 scaleW=%d scaleH=%d pages=1 packed=0' % [img_w, img_h])
	lines.append('page id=0 file="font.png"')
	lines.append('chars count=%d' % (count + 1))
	
	for i in range(count):
		var rect: Rect2 = glyph_rects[i]
		var unicode := CHARSET[i].unicode_at(0)
		lines.append('char id=%d x=%d y=%d width=%d height=%d xoffset=0 yoffset=0 xadvance=%d page=0 chnl=15' % [
			unicode,
			int(rect.position.x),
			int(rect.position.y),
			int(rect.size.x),
			int(rect.size.y),
			int(rect.size.x)
		])
	lines.append('char id=32 x=0 y=0 width=0 height=0 xoffset=0 yoffset=0 xadvance=5 page=0 chnl=15')
	
	var fnt_path := "user://font.fnt"
	var f := FileAccess.open(fnt_path, FileAccess.WRITE)
	f.store_string("\n".join(lines))
	f.close()

	var font := FontFile.new()
	var err := font.load_bitmap_font(fnt_path)
	print("load err: ", err)
	return font


# =========================
# DETECÇÃO ROBUSTA
# =========================
func _detect_glyphs(image: Image) -> Array:
	var rects: Array = []

	var w := image.get_width()
	var h := image.get_height()

	var in_glyph := false
	var start_x := 0

	for x in range(w):
		var has_pixel := _column_has_pixels(image, x, h)

		if not in_glyph and has_pixel:
			in_glyph = true
			start_x = x

		elif in_glyph and not has_pixel:
			in_glyph = false
			rects.append(Rect2(start_x, 0, x - start_x, h))

	# último glyph
	if in_glyph:
		rects.append(Rect2(start_x, 0, w - start_x, h))

	return rects


# =========================
# COLUNA COM TOLERÂNCIA
# =========================
func _column_has_pixels(image: Image, x: int, h: int) -> bool:
	for y in range(h):
		var pixel := image.get_pixel(x, y)

		# tolerância pra anti-alias
		if pixel.a > 0.05:
			return true

	return false
