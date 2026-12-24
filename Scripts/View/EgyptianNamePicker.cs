using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Columns of male and female Egyptian names, read from the game texts.</summary>
public partial class EgyptianNamePicker : Control
{
	[Signal] public delegate void NameSelectedEventHandler(string name);

	private const int TextSection   = 197;
	private const int NamesPerGroup = 20;

	private Label _selected;

	public override void _Ready()
	{
		AddNames(GetNode("%MaleNames"),   header: 0);
		AddNames(GetNode("%FemaleNames"), header: NamesPerGroup + 1);
		GetNode<Button>("%Ok").Pressed += QueueFree;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			QueueFree();
	}

	private void AddNames(Node column, int header)
	{
		for (int i = 1; i <= NamesPerGroup; i++)
		{
			string name = GameText.Get(TextSection, header + i, string.Empty);
			if (name.Length == 0) continue;

			var label = new Label { Text = name, MouseFilter = MouseFilterEnum.Stop };
			label.MouseEntered += () => label.ThemeTypeVariation = "BlueLabel";
			label.MouseExited  += () => label.ThemeTypeVariation = label == _selected ? "YellowLabel" : "";
			label.GuiInput     += @event => OnLabelInput(label, @event);
			column.AddChild(label);
		}
	}

	private void OnLabelInput(Label label, InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;

		if (_selected != null) _selected.ThemeTypeVariation = "";
		_selected = label;
		label.ThemeTypeVariation = "YellowLabel";
		EmitSignal(SignalName.NameSelected, label.Text);
	}
}
