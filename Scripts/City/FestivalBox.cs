using System;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>How long ago the last festival was, how people feel about it, and the button that holds another one, or the festival on its way.</summary>
public partial class FestivalBox : Control
{
	private const int Texts = 58, Advice = 295, Problems = 5, MonthNames = 160, Units = 8;

	/// <summary>A festival was paid for.</summary>
	public event Action Paid;

	private SavedCity _city;
	private CityLife _life;
	private Control _host;
	private bool _isOverCity;

	/// <param name="host">Where the windows go.</param>
	/// <param name="isOverCity">Whether the city, and not the hall of the overseers, is behind them.</param>
	public void Open(SavedCity city, CityLife life, Control host, bool isOverCity = false)
	{
		(_city, _life, _host, _isOverCity) = (city, life, host, isOverCity);
		GetNode<Button>("%Hold").Pressed += Hold;
		Refresh();
	}

	private void Refresh()
	{
		var festivals = _life.Festivals;
		int since     = festivals.MonthsSinceLast, left = festivals.MonthsLeft;
		bool isPreparing = festivals.Preparing != FestivalSize.None;
		Write("%Since", $"{since} {GameText.Get(Units, since == 1 ? 4 : 5, "Months")} {Text(15)}");
		GetNode<CanvasItem>("%Hold").Visible      = !isPreparing;
		GetNode<CanvasItem>("%Preparing").Visible = isPreparing;
		Write("%Hold/Text", Text(festivals.IsTired ? 52 : 16));
		if (isPreparing)
			Write("%Preparing", $"{Text(left > festivals.UsualMonths ? 53 : 34)}   {(left == 1 ? Text(54) : GameText.Get(MonthNames, (_city.CurrentMonth + left) % 12, string.Empty))}");
		int advice = isPreparing ? festivals.Preparing switch { FestivalSize.Common => 10, FestivalSize.Lavish => 20, _ => 31 } + left - 1
			: festivals.IsTired ? since switch { <= 1 => 7, <= 6 => 8, _ => 9 }
			: since switch { <= 1 => 0, <= 6 => 1, <= 12 => 2, <= 18 => 3, <= 24 => 4, <= 30 => 5, _ => 6 };
		Write("%FestivalAdvice", GameText.Get(Advice, advice, string.Empty));
	}

	private void Hold()
	{
		int? problem = _life.Festivals.Problem switch
		{
			FestivalProblem.NoSquare => 88,
			FestivalProblem.NoCredit => 96,
			_                        => null,
		};
		if (problem is { } line)
		{
			ConfirmDialog.ShowNotice(_host, GameText.Get(Problems, line, "Festival"), GameText.Get(Problems, line + 1, string.Empty));
			return;
		}
		var dialog = GD.Load<PackedScene>("res://Ui/festival_dialog.tscn").Instantiate<FestivalDialog>();
		dialog.Ordered += () =>
		{
			Refresh();
			Paid?.Invoke();
		};
		_host.AddChild(dialog);
		dialog.GetNode<CanvasItem>("Hall").Visible = !_isOverCity;
		dialog.Open(_life);
	}

	private void Write(string path, string text) => GetNode<Label>(path).Text = text;
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
