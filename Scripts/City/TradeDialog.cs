using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>What to do with a resource: import it, export it, or keep all of it.</summary>
public partial class TradeDialog : Control
{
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
		GetNode<Label>("%Stock").Text    = $"{life.StockOf(resource)}   {Text(15)}";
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
			if (order == automatic) _commerce.SetLevel(_resource, _life.EnoughOf(_resource));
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
		GetNode<Label>("%StockpileText").Text = $"{Text(isStockpiled ? 26 : 28)}\n{Text(isStockpiled ? 27 : 29)}";
	}

	private void ShowSide(string path, string otherwise, bool isPossible, int whyNot, int offer, int overseer, int level,
		TradeOrder automatic, TradeOrder manual)
	{
		var (button, label) = (GetNode<Button>(path), GetNode<Label>(otherwise));
		(button.Visible, label.Visible) = (isPossible, !isPossible);
		label.Text = Text(whyNot);
		var order  = _commerce.OrderOf(_resource);
		button.GetNode<Label>("Text").Text = order == automatic ? Text(overseer)
			: order == manual ? $"{Text(level)}  {_commerce.LevelOf(_resource) * Commerce.Load}" : Text(offer);
		foreach (string arrow in new[] { "Lower", "Raise" }) button.GetNode<CanvasItem>(arrow).Visible = order == manual;
	}

	private string IndustryText()
	{
		if (!_life.CanMake(_resource) && !_commerce.CanSell(_resource)) return Text(25);
		var (working, idle) = _life.IndustriesOf(_resource);
		if (working + idle == 0) return Text(7);
		if (idle == 0) return $"{working}  {Text(working == 1 ? 8 : 9)}";
		return $"{working}  {Text(12)}  {idle}  {Text(idle == 1 ? 14 : 13)}";
	}

	private static string Text(int line) => GameText.Get(CommerceReport.Texts, line, string.Empty).Trim();

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
