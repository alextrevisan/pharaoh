using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>Presents the mission chosen in Explore History before starting it.</summary>
public partial class MissionBriefing : Control
{
	private const string Indent = "        ";

	public static int MissionId { get; set; }

	public override void _Ready()
	{
		var mission = MissionData.Missions[MissionId];
		GetNode<Label>("%Title").Text       = mission.Title;
		GetNode<Label>("%Subtitle").Text    = mission.Subtitle;
		GetNode<Label>("%Description").Text = Indent + mission.Description.Replace("\n\n", "\n" + Indent);

		GetNode<BaseButton>("%Continue").Pressed += () => GameLauncher.Start(this, new StartMission(MissionId));
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/explore_history.tscn");
}
