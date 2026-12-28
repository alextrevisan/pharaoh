using System;
using System.Linq;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

public partial class OptionsDialog : Control
{
	public override void _Ready()
	{
		var color = GetNode<HSlider>("%CrtColor");
		var mode  = GetNode<OptionButton>("%DisplayMode");
		mode.Selected = (int)GameWindow.Mode;
		mode.ItemSelected += chosen => GameWindow.Mode = (DisplayMode)chosen;
		DropList.Dress(mode);
		var language  = GetNode<OptionButton>("%Language");
		var languages = Language.All;
		foreach (var (_, name) in languages) language.AddItem(name);
		language.Selected = languages.ToList().FindIndex(each => each.Code == Language.Current);
		language.ItemSelected += chosen =>
		{
			SettingsManager.Instance.Language = languages[(int)chosen].Code;
			SettingsManager.Instance.SaveSettings();
			Language.Use(SettingsManager.Instance.Language);
			ShowColor();
		};
		DropList.Dress(language);
		if (City.City.Game != null && GetTree().CurrentScene is City.City) // it has already written most of its texts
			(language.Disabled, language.TooltipText) = (true, GameText.Own("The language can be changed from the main menu"));
		var settings = SettingsManager.Instance;
		Offer("%DebandingToggle", settings.UseDebanding, on => settings.UseDebanding = on);
		Offer("%VideoDebandingToggle", settings.DebandsVideos, on => settings.DebandsVideos = on);
		Offer("%CrtToggle", settings.UseCrt, on => settings.UseCrt = on);
		Offer("%VideoCrtToggle", settings.UseCrtInVideos, on => settings.UseCrtInVideos = on);
		Offer("%SharpenToggle", settings.SharpensVideos, on => settings.SharpensVideos = on);
		color.Value = SettingsManager.Instance.CrtColor;
		ShowColor();
		color.ValueChanged += value =>
		{
			SettingsManager.Instance.CrtColor = (int)value;
			SettingsManager.Instance.SaveSettings();
			ShowColor();
		};
		GetNode<Button>("%Sound").Pressed += () =>
			AddChild(GD.Load<PackedScene>("res://Ui/sound_options.tscn").Instantiate());
		GetNode<Button>("%Game").Pressed += () =>
			AddChild(GD.Load<PackedScene>("res://Ui/game_settings.tscn").Instantiate());
		GetNode<Button>("%Back").Pressed += QueueFree;

		void Offer(string path, bool isOn, Action<bool> change)
		{
			var box = GetNode<CheckBox>(path);
			box.ButtonPressed = isOn;
			box.Toggled += on =>
			{
				change(on);
				settings.SaveSettings();
			};
		}

		void ShowColor() => GetNode<Label>("%CrtColorLabel").Text = GameText.Own("CRT Color {0}%", color.Value);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			QueueFree();
	}
}
