using System;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The company or the ship that waits for the player to choose where it goes, with what the mouse shows meanwhile.</summary>
/// <param name="cellUnderMouse">Null if the mouse is not over the city.</param>
internal sealed class CityOrders(CityInterface ui, CityLife life, CityBuilder builder, CityFigures figures, Func<Vector2I?> cellUnderMouse)
{
	private CompanyOrders _company; // the one that waits
	private ShipOrders _ship;       // the same, of a ship

	/// <summary>The company whose window is open, or null.</summary>
	public CompanyOrders Asked { private get; set; }

	/// <summary>Someone waits. It goes on after a ship sinks or a company is disbanded, until the player does something else.</summary>
	public bool AreAwaited => _company != null || _ship != null;

	/// <summary>The left button picks a company or a ship, and then sends it where the next click is. False if the click was not for them.</summary>
	public bool Command(Vector2I cell)
	{
		if (ui.Category >= 0 || !City.Map.Contains(cell.X, cell.Y)) return false;
		if (_company is { Exists: true } chosen)
		{
			if (chosen.IsAway || chosen.IsCursed) return true; // it does not listen
			chosen.Send(cell.X, cell.Y);
			GiveUp();
			return true;
		}
		if (_ship is { Exists: true } sailing)
		{
			sailing.Send(cell.X, cell.Y);
			Choose((ShipOrders)null);
			return true;
		}
		if (life.Commands.ShipAt(cell.X, cell.Y) is { Obeys: true } ship)
		{
			Choose(ship);
			return true;
		}
		if (life.Commands.CompanyAt(cell.X, cell.Y) is not { } company || company.Count == 0 && !SettingsManager.Instance.ShowsTroops) return false;
		Choose(company);
		return true;
	}

	/// <summary>The mouse pointer tells what whoever waits for orders would do in the cell under it, and its company stands out.</summary>
	public void ShowOrders()
	{
		var cell = ui.HasDialog || ui.Category >= 0 ? null : cellUnderMouse();
		int pointer = builder.Pointer;
		if (cell is { } at)
		{
			if (_company is { Exists: true } company) pointer = (int)life.View.PointerFor(company, at.X, at.Y);
			else if (_ship is { Exists: true } ship) pointer = (int)life.View.PointerFor(ship, at.X, at.Y);
		}
		GameCursor.Instance.Use(pointer);
		figures.Light(!SettingsManager.Instance.LightsCompany ? 0 : (_company ?? Asked)?.Number ?? (cell is { } over ? life.Commands.CompanyAt(over.X, over.Y)?.Number ?? 0 : 0));
	}

	/// <summary>The company waits from now on, or nobody if it is null.</summary>
	public void Choose(CompanyOrders company)
	{
		_company = company;
		_ship    = null;
		if (company == null) ui.CloseTroops();
		else if (SettingsManager.Instance.ShowsTroops) ui.ShowTroops(company);
		ui.ShowChosen(company == null || SettingsManager.Instance.ShowsTroops ? null : GameText.Get(138, company.Name, string.Empty).Trim('"'));
	}

	public void Choose(ShipOrders ship)
	{
		_company = null;
		_ship    = ship;
		ui.ShowChosen(ship == null ? null : GameText.Get(184, ship.IsWarship ? 1 : 0, string.Empty).Trim());
	}

	/// <summary>Nobody waits any more, and the control panel goes back to the buildings.</summary>
	public void GiveUp() => Choose((CompanyOrders)null);
}
