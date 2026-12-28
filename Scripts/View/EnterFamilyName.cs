using Godot;
using pharaoh.Scripts.Core;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.View;

public partial class EnterFamilyName : Control
{
	private LineEdit _nameInput;
	private EgyptianNamePicker _picker;

	public override void _Ready()
	{
		_nameInput = GetNode<LineEdit>("%FamilyNameInput");
		_nameInput.TextSubmitted += _ => OnContinuePressed();
		_nameInput.GrabFocus();

		GetNode<Button>("%ChooseEgyptianName").Pressed += OnChooseEgyptianNamePressed;
		GetNode<BaseButton>("%ContinueButton").Pressed += OnContinuePressed;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } && !IsInstanceValid(_picker))
			GetTree().ChangeSceneToFile("res://Ui/family_registry.tscn");
	}

	private void OnChooseEgyptianNamePressed()
	{
		_picker = GD.Load<PackedScene>("res://Ui/egyptian_name_picker.tscn").Instantiate<EgyptianNamePicker>();
		_picker.NameSelected += name => _nameInput.Text = name;
		AddChild(_picker);
	}

	private void OnContinuePressed()
	{
		string name = _nameInput.Text.Trim();
		if (!FamilyName.IsValid(name))
		{
			_nameInput.GrabFocus();
			return;
		}

		if (!SaveManager.Instance.AddFamily(name))
		{
			GetNode<Label>("%Title").Text = GameText.Own("This name is already being used.");
			_nameInput.GrabFocus();
			return;
		}

		FamilyHome.FamilyName = name;
		GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
	}
}
