using Godot;

namespace pharaoh.Scripts.View;

/// <summary>Button that keeps emitting <c>pressed</c> while held.</summary>
[GlobalClass]
public partial class RepeatButton : TextureButton
{
	private const double Delay    = 0.4;
	private const double Interval = 0.04;

	private double _wait;

	public override void _Ready()
	{
		ActionMode = ActionModeEnum.Press;
		SetProcess(false);
		ButtonDown += () => { _wait = Delay; SetProcess(true); };
		ButtonUp   += () => SetProcess(false);
	}

	public override void _Process(double delta)
	{
		_wait -= delta;
		if (_wait > 0) return;
		_wait = Interval;
		EmitSignal(BaseButton.SignalName.Pressed);
	}
}
