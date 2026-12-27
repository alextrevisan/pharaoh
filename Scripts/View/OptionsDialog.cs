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
		var texts     = GetNode<Button>("%OriginalTexts");
		var languages = Language.All;
		foreach (var (_, name) in languages) language.AddItem(name);
		language.Selected = languages.ToList().FindIndex(each => each.Code == Language.Current);
		language.ItemSelected += chosen =>
		{
			SettingsManager.Instance.Language = languages[(int)chosen].Code;
			SettingsManager.Instance.SaveSettings();
			Language.Use(SettingsManager.Instance.Language);
			ShowColor();
			ShowTexts();
		};
		DropList.Dress(language);
		var copy  = GetNode<FileDialog>("%CopyDialog");
		texts.Pressed     += () => copy.PopupCentered();
		copy.FileSelected += Import;
		copy.DirSelected  += Import;
		ShowTexts();
		if (City.City.Game != null && GetTree().CurrentScene is City.City) // it has already written most of its texts
		{
			(language.Disabled, language.TooltipText) = (true, GameText.Own("The language can be changed from the main menu"));
			texts.Disabled = true;
		}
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

		void ShowTexts()
		{
			texts.Disabled = Language.Current == Language.English;
			texts.Text     = OriginalTexts.IsImported ? "Import again..." : "Import...";
		}

		void Import(string path)
		{
			var  result    = OriginalTexts.Import(path);
			bool hasVideos = result == ImportResult.Done && Videos.Import(path);
			ShowTexts();
			ShowColor();
			ConfirmDialog.ShowNotice(this, GameText.Own("Texts and videos"), result switch
			{
				ImportResult.Done when hasVideos => GameText.Own("The game now has the texts of this copy. Its videos will be ready in a few minutes."),
				ImportResult.Done         => GameText.Own("The game now has the texts of this copy."),
				ImportResult.SameLanguage => GameText.Own("This copy of the game is in English."),
				_                         => GameText.Own("Pharaoh was not found there."),
			});
		}

		void ShowColor() => GetNode<Label>("%CrtColorLabel").Text = GameText.Own("CRT Color {0}%", color.Value);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true })
			QueueFree();
	}
}
