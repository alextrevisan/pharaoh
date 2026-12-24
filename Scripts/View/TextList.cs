using System;
using Godot;

namespace pharaoh.Scripts.View;

/// <summary>
/// Text list of the original game: each line uses the font of the theme's DarkLabel variation, and the
/// selected one that of WhiteLabel. Godot's ItemList cannot change the font per line.
/// </summary>
[Tool]
[GlobalClass]
public partial class TextList : Panel
{
	[Signal] public delegate void ItemSelectedEventHandler(int index);
	[Signal] public delegate void ItemActivatedEventHandler(int index);

	private string[] _items = [];
	private int _selected = -1;
	private int _first;

	[Export] public string[] Items
	{
		get => _items;
		set
		{
			_items = value ?? [];
			_selected = -1;
			_first = 0;
			UpdateScrollBar();
			QueueRedraw();
		}
	}

	[Export] public int RowHeight { get; set; } = 16;
	[Export] public Vector2 TextOffset { get; set; } = new(8, 12);
	[Export] public VScrollBar ScrollBar { get; set; }

	/// <summary>Selected index, or -1.</summary>
	public int Selected => _selected;

	private int VisibleRows => Math.Max(1, (int)((Size.Y - TextOffset.Y) / RowHeight));
	private int LastFirst => Math.Max(0, _items.Length - VisibleRows);

	public override void _Ready()
	{
		if (ScrollBar != null) ScrollBar.ValueChanged += value => ScrollTo((int)value);
		UpdateScrollBar();
	}

	public void Select(int index)
	{
		if (index < 0 || index >= _items.Length) return;
		_selected = index;
		ScrollTo(Math.Clamp(_first, index - VisibleRows + 1, index));
		QueueRedraw();
		EmitSignal(SignalName.ItemSelected, index);
	}

	public override void _Draw()
	{
		var normal   = GetThemeFont("font", "DarkLabel");
		var selected = GetThemeFont("font", "WhiteLabel");
		int fontSize = GetThemeDefaultFontSize();
		float width  = Size.X - TextOffset.X * 2;

		for (int row = 0; row < VisibleRows && _first + row < _items.Length; row++)
		{
			int index = _first + row;
			var font  = index == _selected ? selected : normal;
			var baseline = TextOffset + new Vector2(0, row * RowHeight + font.GetAscent(fontSize));
			DrawString(font, baseline, _items[index], HorizontalAlignment.Left, width, fontSize);
		}
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { Pressed: true } click) return;

		if (click.ButtonIndex == MouseButton.WheelUp) ScrollTo(_first - 1);
		else if (click.ButtonIndex == MouseButton.WheelDown) ScrollTo(_first + 1);
		else if (click.ButtonIndex == MouseButton.Left)
		{
			int row   = Mathf.FloorToInt((click.Position.Y - TextOffset.Y) / RowHeight);
			int index = _first + row;
			if (row < 0 || row >= VisibleRows || index >= _items.Length) return;

			PlayThemeSound(GetThemeSound("pressed_sound", "BaseButton"));
			Select(index);
			if (click.DoubleClick) EmitSignal(SignalName.ItemActivated, index);
		}
		else return;
		AcceptEvent();
	}

	private void ScrollTo(int first)
	{
		_first = Math.Clamp(first, 0, LastFirst);
		ScrollBar?.SetValueNoSignal(_first);
		QueueRedraw();
	}

	private void UpdateScrollBar()
	{
		if (ScrollBar == null || Engine.IsEditorHint()) return;
		ScrollBar.Step     = 1;
		ScrollBar.Page     = 0; // Keeps the grabber at its original size.
		ScrollBar.MaxValue = LastFirst;
		ScrollBar.SetValueNoSignal(_first);
	}
}
