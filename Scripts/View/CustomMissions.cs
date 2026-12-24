using Godot;
using pharaoh.Scripts.Core;
using Pharaoh.Core.GameData;

namespace pharaoh.Scripts.View;

/// <summary>Lists the standalone maps of the game's Maps folder.</summary>
public partial class CustomMissions : Control
{
	private CustomMap[] _maps;
	private ItemList    _list;
	private Button      _play;

	public override void _Ready()
	{
		_maps = CustomMap.LoadAll(GameFolder.Resolve("Maps") ?? string.Empty);
		_list = GetNode<ItemList>("%MapList");
		_play = GetNode<Button>("%Play");

		GetNode<Label>("%Title").AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnLight));
		GetNode<Label>("%MapTitle").AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.LargeBlackOnDark));
		GetNode<Label>("%MapDescription").AddThemeFontOverride("font", FontManager.Instance.GetFont(FontManager.FontType.NormalBlackOnDark));

		foreach (var map in _maps)
			_list.AddItem(map.Title);
		if (_maps.Length == 0)
			GetNode<Label>("%MapDescription").Text = "No maps were found in the Maps folder of your Pharaoh installation.";

		_play.Disabled = true;
		_list.ItemSelected  += ShowMap;
		_list.ItemActivated += Play;
		_play.Pressed       += () => Play(_list.GetSelectedItems()[0]);
		GetNode<Button>("%Exit").Pressed += GoBack;
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			GoBack();
	}

	private void ShowMap(long index)
	{
		GetNode<Label>("%MapTitle").Text       = _maps[index].Title;
		GetNode<Label>("%MapDescription").Text = _maps[index].Description;
		GetNode<ScrollContainer>("%DescriptionScroll").ScrollVertical = 0;
		_play.Disabled = false;
	}

	private void Play(long index) => GameLauncher.Start(this, new StartMap(_maps[index].Path));

	private void GoBack() => GetTree().ChangeSceneToFile("res://Ui/family_home.tscn");
}
