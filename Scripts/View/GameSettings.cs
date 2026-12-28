using System;
using System.Linq;
using Godot;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.View;

/// <summary>
/// Choices about how the game is played, which the original does not have. With none of them the game is like the original.
/// Nothing changes until OK or Apply.
/// </summary>
public partial class GameSettings : Control
{
	private const int TextSection = 45;

	// The box of each choice. A new choice needs a box in the scene, in the tab of its subject, and a line here.
	private static readonly (string Box, Func<SettingsManager, bool> Get, Action<SettingsManager, bool> Set)[] Choices =
	[
		("%GlobalLabor", settings => settings.GlobalLaborPool, (settings, on) => settings.GlobalLaborPool = on),
		("%ForcedWalkers", settings => settings.ForcedWalkers, (settings, on) => settings.ForcedWalkers = on),
		("%Reach", settings => settings.ShowsReach, (settings, on) => settings.ShowsReach = on),
		("%Rounds", settings => settings.ShowsRounds, (settings, on) => settings.ShowsRounds = on),
		("%Trees", settings => settings.ClearsTrees, (settings, on) => settings.ClearsTrees = on),
		("%ClosedStores", settings => settings.StoresStartClosed, (settings, on) => settings.StoresStartClosed = on),
		("%Summary", settings => settings.ShowsSummary, (settings, on) => settings.ShowsSummary = on),
		("%CityStatus", settings => settings.ShowsCityStatus, (settings, on) => settings.ShowsCityStatus = on),
		("%AreaSize", settings => settings.ShowsAreaSize, (settings, on) => settings.ShowsAreaSize = on),
		("%Grid", settings => settings.ShowsGrid, (settings, on) => settings.ShowsGrid = on),
		("%GridAround", settings => settings.ShowsGridAround, (settings, on) => settings.ShowsGridAround = on),
		("%Closing", settings => settings.ClosesBuildings, (settings, on) => settings.ClosesBuildings = on),
		("%CopyOrders", settings => settings.CopiesOrders, (settings, on) => settings.CopiesOrders = on),
		("%StoreUsers", settings => settings.StoresChooseUsers, (settings, on) => settings.StoresChooseUsers = on),
		("%MoreOverlays", settings => settings.ShowsMoreOverlays, (settings, on) => settings.ShowsMoreOverlays = on),
		("%MoreReports", settings => settings.ShowsMoreReports, (settings, on) => settings.ShowsMoreReports = on),
		("%KeepAutosaves", settings => settings.KeepsAutosaves, (settings, on) => settings.KeepsAutosaves = on),
		("%Alerts", settings => settings.AlertsOnly, (settings, on) => settings.AlertsOnly = on),
		("%SendAsked", settings => settings.SendsFromMessages, (settings, on) => settings.SendsFromMessages = on),
		("%Thousands", settings => settings.SeparatesThousands, (settings, on) => settings.SeparatesThousands = on),
		("%Doomed", settings => settings.MarksCleared, (settings, on) => settings.MarksCleared = on),
		("%Selected", settings => settings.LightsSelected, (settings, on) => settings.LightsSelected = on),
		("%Edge", settings => settings.StaysAtEdge, (settings, on) => settings.StaysAtEdge = on),
		("%Backwards", settings => settings.DragsBackwards, (settings, on) => settings.DragsBackwards = on),
		("%NoRightDrag", settings => settings.KeepsRightButton, (settings, on) => settings.KeepsRightButton = on),
		("%Partners", settings => settings.ListsPartners, (settings, on) => settings.ListsPartners = on),
		("%Routes", settings => settings.AnimatesRoutes, (settings, on) => settings.AnimatesRoutes = on),
		("%Animals", settings => settings.MovesGame, (settings, on) => settings.MovesGame = on),
		("%Troops", settings => settings.ShowsTroops, (settings, on) => settings.ShowsTroops = on),
		("%SlowAttacks", settings => settings.SlowsForAttacks, (settings, on) => settings.SlowsForAttacks = on),
		("%Company", settings => settings.LightsCompany, (settings, on) => settings.LightsCompany = on),
		("%Products", settings => settings.ShowsProducts, (settings, on) => settings.ShowsProducts = on),
		("%DismissWarnings", settings => settings.DismissesWarnings, (settings, on) => settings.DismissesWarnings = on),
		("%OldMessages", settings => settings.DeletesOldMessages, (settings, on) => settings.DeletesOldMessages = on),
		("%ShuffleMusic", settings => settings.ShufflesMusic, (settings, on) => settings.ShufflesMusic = on),
		("%KeepYears", settings => settings.KeepsYears, (settings, on) => settings.KeepsYears = on),
	];

	public override void _Ready()
	{
		var settings = SettingsManager.Instance;
		var boxes    = Choices.Select(choice => GetNode<CheckBox>(choice.Box)).ToArray();
		var apply    = GetNode<Button>("%Apply");
		for (int i = 0; i < boxes.Length; i++)
		{
			boxes[i].ButtonPressed = Choices[i].Get(settings);
			boxes[i].Toggled += _ => ShowIfChanged();
		}

		GetNode<Button>("%Ok").Text     = GameText.Get(TextSection, 4, "OK");
		GetNode<Button>("%Cancel").Text = GameText.Get(TextSection, 1, "Cancel");
		GetNode<Button>("%Ok").Pressed += () =>
		{
			Apply();
			QueueFree();
		};
		apply.Pressed += Apply;
		GetNode<Button>("%Defaults").Pressed += () =>
		{
			foreach (var box in boxes) box.ButtonPressed = false;
		};
		GetNode<Button>("%Cancel").Pressed += QueueFree;

		void Apply()
		{
			for (int i = 0; i < boxes.Length; i++) Choices[i].Set(settings, boxes[i].ButtonPressed);
			settings.SaveSettings();
			ShowIfChanged();
		}

		void ShowIfChanged() => apply.Disabled = !boxes.Where((box, i) => box.ButtonPressed != Choices[i].Get(settings)).Any();
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
