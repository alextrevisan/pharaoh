using System.Collections.Generic;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What a storage yard, a granary or a bazaar should do with each resource. The changes are made at once.</summary>
public partial class OrdersPanel : Control
{
	private const int Yard = 99, Granary = 98, Bazaar = 97; // sections of the game texts
	private const int AcceptNone = 7, Refuse = 8, Accept = 18, Get = 19, EmptyFood = 20, Empty = 21, FirstPart = 25, All = 28, OfYard = 29, OfGranary = 30, Fill = 32;
	private const int Buy = 8, DontBuy = 9;

	private readonly List<(int Resource, Control Row)> _rows = [];
	private Instructions _instructions;

	// What the player copied, for the buildings of the same kind.
	private static (int Type, byte[] Orders)? _copied;

	public void Open(Instructions instructions)
	{
		_instructions = instructions;
		GetNode<Label>("%Title").Text = instructions.Type switch
		{
			BuildingCatalog.Granary => Text(6, Granary),
			BuildingCatalog.Bazaar  => Text(7, Bazaar),
			_                       => Text(3),
		};
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		var refuseAll = GetNode<Button>("%RefuseAll");
		refuseAll.Text       = Text(AcceptNone);
		refuseAll.Pressed   += () => Change(instructions.Orders.RefuseAll);
		// The space stays, to keep the check mark in its corner.
		if (instructions.IsBazaar) (refuseAll.Disabled, refuseAll.Modulate) = (true, Colors.Transparent);

		OfferCopies();
		foreach (int resource in instructions.Resources) AddRow(resource);
		Refresh();
	}

	private void OfferCopies()
	{
		var (copy, paste) = (GetNode<Button>("%Copy"), GetNode<Button>("%Paste"));
		copy.Visible = paste.Visible = SettingsManager.Instance.CopiesOrders;
		copy.Pressed += () =>
		{
			_copied = (_instructions.Type, _instructions.Orders.Copy());
			Allow();
		};
		paste.Pressed += () => Change(() => _instructions.Orders.Paste(_copied.Value.Orders));
		Allow();

		void Allow() => paste.Disabled = _copied?.Type != _instructions.Type;
	}

	private void AddRow(int resource)
	{
		var row = (Control)GetNode("%Row").Duplicate();
		row.Name    = $"Row{resource}";
		row.Visible = true;
		row.GetNode<TextureRect>("Icon").Texture = row.GetNode<TextureRect>("OtherIcon").Texture = CommerceReport.IconOf(resource);
		row.GetNode<Control>("OtherIcon").Visible = _instructions.IsBazaar;
		row.GetNode<Label>("Name").Text = CommerceReport.NameOf(resource);
		row.GetNode<BaseButton>("Order").Pressed += () => Change(() => _instructions.Orders.Advance(resource, _instructions.IsBazaar));
		row.GetNode<BaseButton>("Lower").Pressed += () => Change(() => _instructions.Orders.ChangeLimit(resource, -1));
		row.GetNode<BaseButton>("Raise").Pressed += () => Change(() => _instructions.Orders.ChangeLimit(resource, 1));
		GetNode("%List").AddChild(row);
		_rows.Add((resource, row));
	}

	private void Change(System.Action change)
	{
		change();
		Refresh();
	}

	private void Refresh()
	{
		foreach (var (resource, row) in _rows)
		{
			var order  = _instructions.Orders[resource];
			bool isIn  = order is StorageOrder.Accept or StorageOrder.Get;
			var label  = row.GetNode<Label>("Order/Text");
			label.Text = TextOf(order, _instructions.Orders.LimitOf(resource) / StorageOrders.Quarter);
			label.ThemeTypeVariation = isIn ? "WhiteLabel" : "YellowLabel";
			row.GetNode<Control>("Lower").Visible = row.GetNode<Control>("Raise").Visible = isIn && !_instructions.IsBazaar;
		}
	}

	private string TextOf(StorageOrder order, int quarters)
	{
		if (_instructions.IsBazaar) return Text(order == StorageOrder.Accept ? Buy : DontBuy, Bazaar);
		bool isGranary = _instructions.Type == BuildingCatalog.Granary;
		if (order == StorageOrder.Refuse) return Text(Refuse);
		if (order == StorageOrder.Empty) return Text(isGranary ? EmptyFood : Empty);
		bool isAll = quarters * StorageOrders.Quarter == StorageOrders.Capacity, isGetting = order == StorageOrder.Get;
		return isAll ? $"{Text(isGetting ? Get : Accept)} {Text(All)}"
			: $"{Text(isGetting ? Get : Fill)} {Text(FirstPart + quarters - 1)} {Text(isGranary ? OfGranary : OfYard)}";
	}

	private static string Text(int line, int section = Yard) => GameText.Get(section, line, string.Empty).Trim();

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
