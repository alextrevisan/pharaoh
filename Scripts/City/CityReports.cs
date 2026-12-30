using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The windows with what the player asks about the city: a building, a company, a ship, the overseers and the kingdom.</summary>
/// <param name="edge">Where the control panel starts. Some of the windows end there.</param>
internal sealed class CityReports(CityWindows windows, CityMessages messages, Func<float> edge)
{
	/// <summary>The player wants to see a cell of the city.</summary>
	public event Action<Vector2I> Visited;
	/// <summary>Something that was done in a window cost money.</summary>
	public event Action Paid;

	private SavedCity _city;
	private CityLife _life;
	private int _lastOverseer = Overseers.Treasury;

	/// <summary>The city the windows are about.</summary>
	public void Report(SavedCity city, CityLife life) => (_city, _life) = (city, life);

	/// <summary>Opens the information panel over the city. Time stops until it closes.</summary>
	/// <param name="closing">For a workplace that the player may close: whether it is, and what does it.</param>
	public void Inform(Report report, Func<PersonReport, Texture2D> viewOf = null, Instructions instructions = null, Action<PersonReport> onMet = null, (bool IsClosed, Action<bool> Change)? closing = null)
	{
		var panel = windows.Open<InfoPanel>("info_panel", window =>
		{
			if (onMet != null) window.Met += onMet;
		});
		panel.OffsetRight = edge();
		panel.Open(report, viewOf, each => _city != null && Overseers.IsIn(each, _city));
		panel.HelpAsked += () => windows.OpenHelp(report.Help);
		if (_city != null && report.IsFestivalSquare) panel.OfferFestival(_city, _life, () => Paid?.Invoke());
		if (_city != null && report.Vault != null) panel.OfferTaxes(_city.Accounts);
		if (_city != null && report.People.Count == 0) panel.OfferOverseers(report.Overseers.Select(each => (int)each).Where(each => Overseers.IsIn(each, _city)));
		panel.OverseerAsked += overseer =>
		{
			panel.QueueFree();
			Visit(overseer);
		};
		if (closing is { } offer && report.People.Count == 0) panel.OfferClosing(offer.IsClosed, offer.Change);
		if (report.Orders is not { } text || instructions == null) return;
		if (instructions.Users.Count > 0 && SettingsManager.Instance.StoresChooseUsers) panel.OfferUsers(instructions);
		panel.OfferOrders(text, onClosed =>
		{
			var orders = windows.Open<OrdersPanel>("orders_panel");
			orders.OffsetRight = panel.OffsetRight;
			orders.Open(instructions);
			orders.TreeExited += onClosed;
		});
	}

	/// <summary>Opens the panel of a company over the city.</summary>
	public void Inform(CompanyOrders company, Action onClosed)
	{
		var panel = windows.Open<CompanyPanel>("company_panel");
		panel.OffsetRight = edge();
		panel.HelpAsked  += () => windows.OpenHelp(HelpTopics.Forts);
		panel.TreeExited += onClosed;
		panel.Open(_life, company);
	}

	/// <summary>Opens the panel of a ship over the city. The player may have to say where it goes.</summary>
	public void Inform(ShipOrders ship, Action onPlaceNeeded)
	{
		var panel = windows.Open<ShipPanel>("ship_panel");
		panel.OffsetRight = edge();
		panel.Open(ship, onPlaceNeeded);
	}

	/// <summary>Opens the report of an overseer, by its place in the menu.</summary>
	public void Visit(int overseer)
	{
		if (_city == null)
		{
			NotAvailable();
			return;
		}
		if (!Overseers.IsIn(overseer, _city))
		{
			messages.Warn(GameText.Get(19, 11, "Not available in this assignment!"));
			return;
		}
		var window = windows.Open<Overseers>("overseers");
		window.Changed += each => _lastOverseer = each;
		window.Paid    += () => Paid?.Invoke();
		window.HelpAsked += each => windows.OpenHelp(HelpTopics.OfOverseer(each));
		window.Visited += cell =>
		{
			window.QueueFree();
			Visited?.Invoke(cell);
		};
		window.MapAsked += () =>
		{
			window.QueueFree();
			OpenKingdom();
		};
		window.Open(overseer, _city, _life);
	}

	/// <summary>Opens the last overseer that was seen, or the treasury.</summary>
	public void VisitLast() => Visit(_lastOverseer);

	/// <summary>The map of the kingdom. The missions with nobody to trade with do not have it.</summary>
	public void OpenKingdom()
	{
		if (_city == null || !_city.Permissions.CanTrade || !_city.Commerce.Partners.Any())
		{
			messages.Warn(GameText.Get(19, 11, "Not available in this assignment!"));
			return;
		}
		var map = windows.Open<KingdomMap>("kingdom_map");
		map.RouteOpened   += () => Paid?.Invoke();
		map.OverseerAsked += () =>
		{
			map.QueueFree();
			Visit(Overseers.Commerce);
		};
		map.Open(_city, _life);
	}

	private void NotAvailable() => ConfirmDialog.ShowNotice(windows.Place, GameText.Own("Not available yet"), GameText.Own("This part of the game does not exist yet."));
}
