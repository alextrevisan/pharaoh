using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Where the campaign divides, the family picks on the map the city that it governs next.</summary>
public partial class ChooseCity : Control
{
	private const int Texts    = 144;
	private const int FirstMap = 492;

	private static CampaignSection _campaign;
	private static CampaignStep    _step;

	/// <summary>Goes on after this step of the campaign: to the next mission or, if there are several, to the map.</summary>
	/// <returns>False if the campaign ends there.</returns>
	public static bool GoOn(Node from, CampaignSection campaign, CampaignStep step, int savings)
	{
		if (campaign.After(step) is not { } next) return false;

		MissionBriefing.Savings = savings;
		if (step.Choices.Length > 1)
		{
			(_campaign, _step) = (campaign, step);
			from.GetTree().ChangeSceneToFile("res://Ui/choose_city.tscn");
		}
		else Open(from, next);
		return true;
	}

	private static void Open(Node from, CampaignStep step)
	{
		MissionBriefing.MissionId = step.Mission ?? 0;
		from.GetTree().ChangeSceneToFile("res://Ui/mission_briefing.tscn");
	}

	public override void _Ready()
	{
		if (_step == null) return; // scene opened directly from the editor

		GetNode<Label>("%Title").Text       = GameText.Get(Texts, _step.Title, string.Empty);
		GetNode<Label>("%Description").Text = GameText.Get(Texts, 0, "Click on a city to govern");
		GetNode<TextureRect>("%Map").Texture = GD.Load<Texture2D>($"vfs://Pharaoh_Unloaded.sg3/{FirstMap + _step.Picture}.png");

		var proceed = GetNode<Button>("%Continue");
		var cities  = GetNode("%Cities").GetChildren().Cast<BaseButton>().ToArray();
		foreach (var (city, i) in cities.Select((city, i) => (city, i)))
		{
			city.Visible = i < _step.Choices.Length;
			if (!city.Visible) continue;

			var choice = _step.Choices[i];
			city.Position = new Vector2(choice.X, choice.Y);
			city.Pressed += () =>
			{
				GetNode<Label>("%Description").Text = GameText.Get(Texts, choice.Text, string.Empty);
				proceed.Show();
			};
		}
		proceed.Pressed += () => Open(this, _campaign.After(_step, System.Array.FindIndex(cities, city => city.ButtonPressed)));
	}
}
