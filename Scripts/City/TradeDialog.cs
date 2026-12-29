using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>What to do with a resource: import it, export it, or keep all of it.</summary>
public partial class TradeDialog : ClosableWindow
{
	private static readonly TextSection Texts = CommerceReport.Texts;
	private const int Tips = 68, OrderTip = 112, LevelTip = 110;

	private int _resource;
	private Commerce _commerce;
	private CityLife _life;

	public void Open(int resource, Commerce commerce, CityLife life)
	{
		(_resource, _commerce, _life) = (resource, commerce, life);
		GetNode<TextureRect>("%Icon").Texture = CommerceReport.IconOf(resource);
		GetNode<Label>("%Name").Text     = CommerceReport.NameOf(resource);
		GetNode<Label>("%Industry").Text = IndustryText();
		GetNode<Label>("%Stock").Text    = $"{life.Records.StockOf(resource)}   {Texts[15]}";
		GetNode<BaseButton>("%Close").Pressed += QueueFree;

		SetUp("%Import", TradeOrder.ImportAsNeeded, TradeOrder.Import);
		SetUp("%Export", TradeOrder.ExportSurplus, TradeOrder.Export);
		GetNode<Button>("%Stockpile").Pressed += () =>
		{
			_commerce.SetStockpiled(_resource, !_commerce.IsStockpiled(_resource));
			Refresh();
		};
		Refresh();
	}

	private void SetUp(string path, TradeOrder automatic, TradeOrder manual)
	{
		var button = GetNode<Button>(path);
		button.TooltipText = GameText.Get(Tips, OrderTip, string.Empty);
		// Each click goes from nothing to letting the overseer decide, then to the player's own level, and back.
		button.Pressed += () =>
		{
			var order = _commerce.OrderOf(_resource);
			if (order == automatic) _commerce.SetLevel(_resource, _life.Records.EnoughOf(_resource));
			_commerce.SetOrder(_resource, order == automatic ? manual : order == manual ? TradeOrder.None : automatic);
			Refresh();
		};
		foreach (var (name, change) in new[] { ("Lower", -1), ("Raise", 1) })
		{
			var arrow = button.GetNode<BaseButton>(name);
			arrow.TooltipText = GameText.Get(Tips, LevelTip, string.Empty);
			arrow.Pressed    += () =>
			{
				_commerce.SetLevel(_resource, _commerce.LevelOf(_resource) + change);
				Refresh();
			};
		}
	}

	private void Refresh()
	{
		bool canBuy = _commerce.CanBuy(_resource), canSell = _commerce.CanSell(_resource);
		ShowSide("%Import", "%NoImport", _commerce.CanBuy(_resource, isOpen: true), canBuy ? 34 : 41, 39, 43, 19, TradeOrder.ImportAsNeeded, TradeOrder.Import);
		ShowSide("%Export", "%NoExport", _commerce.CanSell(_resource, isOpen: true), canSell ? 35 : 42, 40, 44, 20, TradeOrder.ExportSurplus, TradeOrder.Export);
		bool isStockpiled = _commerce.IsStockpiled(_resource);
		GetNode<Label>("%StockpileText").Text = $"{Texts[isStockpiled ? 26 : 28]}\n{Texts[isStockpiled ? 27 : 29]}";
	}

	private void ShowSide(string path, string otherwise, bool isPossible, int whyNot, int offer, int overseer, int level,
		TradeOrder automatic, TradeOrder manual)
	{
		var (button, label) = (GetNode<Button>(path), GetNode<Label>(otherwise));
		(button.Visible, label.Visible) = (isPossible, !isPossible);
		label.Text = Texts[whyNot];
		var order  = _commerce.OrderOf(_resource);
		button.GetNode<Label>("Text").Text = order == automatic ? Texts[overseer]
			: order == manual ? $"{Texts[level]}  {_commerce.LevelOf(_resource) * Commerce.Load}" : Texts[offer];
		foreach (string arrow in new[] { "Lower", "Raise" }) button.GetNode<CanvasItem>(arrow).Visible = order == manual;
	}

	private string IndustryText()
	{
		if (!_life.Records.CanMake(_resource) && !_commerce.CanSell(_resource)) return Texts[25];
		var (working, idle) = _life.Records.IndustriesOf(_resource);
		if (working + idle == 0) return Texts[7];
		if (idle == 0) return $"{working}  {Texts[working == 1 ? 8 : 9]}";
		return $"{working}  {Texts[12]}  {idle}  {Texts[idle == 1 ? 14 : 13]}";
	}
}
