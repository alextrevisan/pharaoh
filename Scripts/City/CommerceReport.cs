using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>Every resource of the city, with what is done with it or what it costs.</summary>
public partial class CommerceReport : OverseerReport
{
	public const int Texts = 54, FirstIcon = 466, FirstOfExpansion = 203;
	private const int Names = 23, Tips = 68, PricesTip = 108;
	private const int Weapons = 10, Chariots = 28;
	private static readonly int[] Stones = [24, 25, 26, 30];

	/// <summary>The player wants to see the map of the kingdom.</summary>
	public event Action MapAsked;

	private SavedCity _city;
	private CityLife _life;

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		GetNode<Label>("%Hint").Text        = Text(1);
		GetNode<Label>("%Buyers").Text      = Text(22);
		GetNode<Label>("%Sellers").Text     = Text(23);
		var map = GetNode<Button>("%Map");
		map.GetNode<Label>("Text").Text = Text(30);
		map.Pressed += () => MapAsked?.Invoke();
		var prices = GetNode<Button>("%Prices");
		prices.TooltipText = GameText.Get(Tips, PricesTip, string.Empty);
		prices.Toggled    += _ => Refresh();
		Refresh();
	}

	private void Refresh()
	{
		var prices = GetNode<Button>("%Prices");
		bool isPriceList = prices.ButtonPressed;
		prices.GetNode<Label>("Text").Text = Text(isPriceList ? 46 : 2);
		GetNode<CanvasItem>("%Hint").Visible    = !isPriceList;
		GetNode<CanvasItem>("%Buyers").Visible  = isPriceList;
		GetNode<CanvasItem>("%Sellers").Visible = isPriceList;

		var list = GetNode("%Goods");
		foreach (var old in list.GetChildren())
		{
			list.RemoveChild(old);
			old.QueueFree();
		}
		var scene = GD.Load<PackedScene>("res://Ui/trade_row.tscn");
		foreach (int each in _life.Goods)
		{
			int resource = each;
			var row = scene.Instantiate<Button>();
			row.Name = $"Good{resource}";
			row.GetNode<TextureRect>("Icon").Texture = IconOf(resource);
			row.GetNode<Label>("Name").Text = NameOf(resource);
			if (isPriceList)
			{
				var (buyer, seller) = _city.Commerce.PriceOf(resource);
				row.GetNode<Label>("Buyer").Text  = buyer.ToString();
				row.GetNode<Label>("Seller").Text = seller.ToString();
				row.GetNode<Label>("Unit").Text   = Text(resource == Weapons ? 47 : resource == Chariots ? 48 : Stones.Contains(resource) ? 49 : 50);
				row.MouseFilter = MouseFilterEnum.Ignore;
			}
			else
			{
				row.GetNode<Label>("Stock").Text       = _life.StockOf(resource).ToString();
				row.GetNode<Label>("Stockpiled").Text  = _city.Commerce.IsStockpiled(resource) ? Text(3) : string.Empty;
				row.GetNode<Label>("Order").Text       = OrderText(resource);
				row.Pressed += () => Open(resource);
			}
			list.AddChild(row);
		}
	}

	private string OrderText(int resource)
	{
		var commerce = _city.Commerce;
		int level = commerce.LevelOf(resource) * Commerce.Load;
		switch (commerce.OrderOf(resource))
		{
			case TradeOrder.Import:         return $"{Text(5)}  {level}";
			case TradeOrder.Export:         return $"{Text(6)}  {level}";
			case TradeOrder.ImportAsNeeded: return Text(37);
			case TradeOrder.ExportSurplus:  return Text(38);
		}
		bool canBuy = commerce.CanBuy(resource, isOpen: true), canSell = commerce.CanSell(resource, isOpen: true);
		if (canBuy || canSell) return Text(canBuy && canSell ? 33 : canBuy ? 31 : 32);
		(canBuy, canSell) = (commerce.CanBuy(resource), commerce.CanSell(resource));
		return canBuy || canSell ? Text(canBuy && canSell ? 36 : canBuy ? 34 : 35) : string.Empty;
	}

	private void Open(int resource)
	{
		var dialog = GD.Load<PackedScene>("res://Ui/trade_dialog.tscn").Instantiate<TradeDialog>();
		AddChild(dialog);
		dialog.TreeExited += () =>
		{
			if (IsInsideTree() && !IsQueuedForDeletion()) Refresh();
		};
		dialog.Open(resource, _city.Commerce, _life);
	}

	/// <summary>Money has no icon of its own. Gold stands for it, as in the windows of the original that pay something.</summary>
	public static Texture2D IconOf(int resource) => resource == EventItems.Deben ? IconOf(BuildingCatalog.Gold) : GD.Load<Texture2D>(resource is >= BuildingCatalog.Oil and <= BuildingCatalog.Marble
		? $"vfs://Expansion.sg3/{FirstOfExpansion + resource}.png" : $"vfs://Pharaoh_General.sg3/{FirstIcon + resource}.png");
	public static string NameOf(int resource) => GameText.Get(Names, resource, string.Empty);
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
