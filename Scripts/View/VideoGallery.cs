using System.Linq;
using Godot;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.Core.Data;

namespace pharaoh.Scripts.View;

/// <summary>The videos that the families of the player have come to, to see them again.</summary>
public partial class VideoGallery : Control
{
	// The buttons have the names of the campaigns.
	private static readonly (string Button, string Campaign)[] Campaigns =
	[
		("%Predynastic", "PREDYNASTIC_PERIOD"), ("%Archaic", "ARCHAIC_PERIOD"), ("%Old", "OLD_KINGDOM"), ("%Middle", "MIDDLE_KINGDOM"), ("%New", "NEW_KINGDOM"),
	];

	public override void _Ready()
	{
		var families = SaveManager.Instance.GetFamilies().Select(SaveManager.ReadProgress).ToArray();
		SetUp("%Intro", Videos.Intro, true);
		foreach (var (button, key) in Campaigns)
		{
			var campaign = MissionData.FindCampaign(key);
			if (campaign != null) GetNode<Button>(button).Text = campaign.Name;
			SetUp(button, Videos.OfCampaign(key), campaign is { MissionIds.Length: > 0 } && families.Any(progress => ExploreHistory.IsReached(progress, campaign.MissionIds[0])));
		}
		SetUp("%Ending", Videos.Ending, families.Any(progress => MissionResults.HasFinishedPharaoh(progress)));
		GetNode<Button>("%Back").Pressed += GoBack;
	}

	private void SetUp(string path, string video, bool isReached)
	{
		var  button  = GetNode<Button>(path);
		bool isReady = Videos.IsReady(video);
		button.Disabled    = !isReached || !isReady;
		button.TooltipText = !isReached ? GameText.Own("No family has come to this video yet")
			: !isReady ? GameText.Own("This video is not ready: it needs ffmpeg, and takes a few minutes the first time") : string.Empty;
		button.Pressed += async () => await VideoScreen.Play(this, video);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) GoBack();
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/main_menu.tscn");
}
