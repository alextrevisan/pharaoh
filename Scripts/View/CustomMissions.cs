using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>Standalone maps from the Maps folder.</summary>
public partial class CustomMissions : Control
{
	private CustomMap[] _maps;
	private TextList    _list;

	public override void _Ready()
	{
		_maps = CustomMap.LoadAll(GameFolder.Resolve("Maps") ?? string.Empty);
		_list = GetNode<TextList>("%MapList");
		var play = GetNode<BaseButton>("%Play");

		_list.ItemSelected  += ShowMap;
		_list.ItemActivated += Play;
		play.Pressed        += () => Play(_list.Selected);
		GetNode<BaseButton>("%Exit").Pressed += GoBack;

		_list.Items   = _maps.Select(m => m.Name).ToArray();
		play.Disabled = _maps.Length == 0;
		if (_maps.Length == 0)
		{
			GetNode<Control>("%Objectives").Visible = false;
			GetNode<Label>("%Notice").Text = GameText.Own("No maps were found in the Maps folder of your Pharaoh installation.");
		}
		_list.Select(0);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private void ShowMap(int index)
	{
		var map      = _maps[index];
		var scenario = ScenarioFile.LoadMap(map.Path);

		GetNode<ObjectivesPanel>("%Objectives").ShowScenario(map.Name, scenario?.Subtitle ?? map.Title, scenario);
		GetNode<TextureRect>("%MapImage").Texture = scenario == null ? null : ScenarioText.Picture(scenario);
		GetNode<Label>("%Notice").Text    = scenario == null ? GameText.Own("This map file could not be read.") : string.Empty;
		GetNode<BaseButton>("%Play").Disabled = scenario == null;
	}

	private void Play(int index)
	{
		if (!GetNode<BaseButton>("%Play").Disabled)
			GameLauncher.Start(this, new StartMap(_maps[index].Path));
	}

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
}
