using System;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>How a ship of the city is, and the orders it may take. The right button or the check mark closes it.</summary>
public partial class ShipPanel : Control
{
	private const int Ships = 184; // section of the game texts
	private const int HullLabel = 2, FirstHull = 3, FatigueLabel = 27, FirstFatigue = 28;

	// Each order with its picture and the line of its name. The next line describes it.
	private static readonly (ShipOrder Order, int Picture, int Line)[] OfWarship =
		[(ShipOrder.Hold, 278, 9), (ShipOrder.Engage, 279, 11), (ShipOrder.Seek, 280, 13), (ShipOrder.Repair, 281, 15), (ShipOrder.Return, 282, 17)];
	private static readonly (ShipOrder Order, int Picture, int Line)[] OfTransport =
		[(ShipOrder.Hold, 284, 19), (ShipOrder.Evade, 285, 21), (ShipOrder.Embark, 286, 23), (ShipOrder.Disembark, 287, 25), (ShipOrder.Repair, 288, 15), (ShipOrder.Return, 289, 17)];
	private const string Pictures = "vfs://Pharaoh_Unloaded.sg3/";
	private const int OnBoard = 34;

	private ShipOrders _ship;
	private (ShipOrder Order, int Picture, int Line)[] Orders => _ship.IsWarship ? OfWarship : OfTransport;

	/// <summary>After an order that needs a place, the player chooses it on the map.</summary>
	public void Open(ShipOrders ship, Action onPlaceNeeded)
	{
		_ship = ship;
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GetNode<Label>("%Title").Text = Text(ship.IsWarship ? 1 : 0);
		foreach (var (order, picture, line) in Orders)
		{
			// The company gets in or out with the same button.
			if (order == (ship.Aboard == null ? ShipOrder.Disembark : ShipOrder.Embark)) continue;
			var button = GetNode<Button>("%Order").Duplicate() as Button;
			button!.Name         = order.ToString();
			button.Icon          = Picture(picture, isGray: !ship.CanTake(order));
			button.TooltipText   = Text(line);
			button.Visible       = true;
			button.Disabled      = !ship.CanTake(order);
			button.MouseEntered += () => About(line);
			button.MouseExited  += AboutCurrent;
			button.SetPressedNoSignal(ship.Current == order);
			button.Pressed      += () =>
			{
				ship.Give(order);
				QueueFree();
				if (order is ShipOrder.Hold or ShipOrder.Engage or ShipOrder.Embark or ShipOrder.Disembark) onPlaceNeeded();
			};
			GetNode("%Orders").AddChild(button);
		}
		GetNode<Label>("%HullLabel").Text = Text(HullLabel);
		GetNode<Label>("%Hull").Text      = HullOf(ship);
		if (ship.IsWarship) Tell("%Crew", Text(FatigueLabel), FatigueOf(ship));
		else if (ship.Aboard is { } company)
		{
			string kind = Text(company.Kind switch { SoldierKind.Archers => 31, SoldierKind.Charioteers => 32, _ => 33 });
			Tell("%Crew", $"{kind} {CompanyPanel.Text(company.Name)}", Text(OnBoard));
			Tell("%Soldiers", CompanyPanel.Text(CompanyPanel.SoldiersLabel), $"{company.Count}");
			Tell("%Health", CompanyPanel.Text(CompanyPanel.HealthLabel), CompanyPanel.HealthOf(company));
			Tell("%Experience", CompanyPanel.Text(CompanyPanel.ExperienceLabel), CompanyPanel.ExperienceOf(company));
			Tell("%Morale", CompanyPanel.Text(CompanyPanel.MoraleLabel), CompanyPanel.MoraleOf(company));
		}
		AboutCurrent();
	}

	internal static string HullOf(ShipOrders ship)    => Text(FirstHull + ship.Hull);
	internal static string FatigueOf(ShipOrders ship) => Text(FirstFatigue + ship.Fatigue);

	private void Tell(string path, string label, string text)
	{
		GetNode<Label>(path + "Label").Text = label;
		GetNode<Label>(path).Text           = text;
	}

	private void About(int line)
	{
		GetNode<Label>("%OrderName").Text = line == 0 ? string.Empty : Text(line);
		GetNode<Label>("%About").Text     = line == 0 ? string.Empty : Text(line + 1);
	}

	private static Texture2D Picture(int number, bool isGray)
	{
		var picture = GD.Load<Texture2D>($"{Pictures}{number}.png");
		if (!isGray || picture == null) return picture;
		var image = picture.GetImage();
		image.Convert(Image.Format.L8);
		return ImageTexture.CreateFromImage(image);
	}

	private void AboutCurrent()
	{
		About(0);
		foreach (var (order, _, line) in Orders)
			if (_ship.Current == order) About(line);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}

	private static string Text(int line) => GameText.Get(Ships, line, string.Empty).Trim();
}
