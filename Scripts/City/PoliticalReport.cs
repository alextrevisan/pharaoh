using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The standing of the city in the kingdom, the money of the family, and what Pharaoh and other cities ask for.</summary>
public partial class PoliticalReport : OverseerReport
{
	private const int Texts = 52, FirstOpinion = 22, PointsPerOpinion = 5;
	private const int Units = 8, Questions = 5, Compliance = 12, Ranks = 32, FirstSalary = 4;

	/// <summary>Money went to the city.</summary>
	public event Action Paid;

	private SavedCity _city;
	private CityLife _life;

	public override void _Ready() => GemScrollBar.Cover(GetNode<ScrollContainer>("Scroll").GetVScrollBar());

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		GetNode<Label>("%None").Text = Text(21);
		GetNode<Label>("%NoMansion").Text = Text(78);
		SetUp("%Gift", 49, 133, "gift_dialog");
		SetUp("%Donate", 2, 96, "donation_dialog");
		SetUp("%Salary", 15, 97, "salary_dialog");
		Refresh();
	}

	private void SetUp(string path, int text, int tip, string dialog)
	{
		var button = GetNode<Button>(path);
		button.Text     = Text(text);
		button.TooltipText = GameText.Get(68, tip, string.Empty);
		button.Pressed += () => FamilyDialog.Open(dialog, this, _city.Family, () =>
		{
			Refresh();
			Paid?.Invoke();
		});
	}

	private void Refresh()
	{
		GetNode<Label>("%Rating").Text  = $"{Text(0)} {_city.Kingdom}";
		GetNode<Label>("%Opinion").Text = Text(FirstOpinion + _city.Kingdom / PointsPerOpinion);

		var family = _city.Family;
		GetNode<Label>("%Rank").Text    = GameText.Get(Ranks, family.Rank, string.Empty);
		GetNode<Label>("%Savings").Text = $"{Text(1)} {family.Savings} {GameText.Get(6, 0, "Db")}";
		GetNode<Label>("%Stolen").Text  = $"{family.StolenThisYear} {Text(79)}";
		GetNode<CanvasItem>("%Stolen").Visible = family.StolenThisYear > 0;
		GetNode<Button>("%Salary").Text     = $"{Text(FirstSalary + family.SalaryRank)} {family.Salary} {Text(3)}";
		GetNode<Button>("%Salary").Visible  = family.HasMansion;
		GetNode<CanvasItem>("%NoMansion").Visible = !family.HasMansion;

		var list = GetNode("%Requests");
		foreach (var old in list.GetChildren())
		{
			list.RemoveChild(old);
			old.QueueFree();
		}
		var requests = _life.Requests;
		GetNode<CanvasItem>("%None").Visible = requests.Count == 0;
		var scene = GD.Load<PackedScene>("res://Ui/request_row.tscn");
		foreach (var request in requests)
		{
			bool isMoney = request.Item == EventItems.Deben;
			var row = scene.Instantiate<Button>();
			row.GetNode<TextureRect>("Icon").Texture = CommerceReport.IconOf(request.Item);
			row.GetNode<Label>("Asked").Text = $"{EventTexts.AmountOf(request.Item, request.Amount)} {CommerceReport.NameOf(request.Item)}";
			row.GetNode<Label>("Time").Text  =
				$"{request.MonthsLeft} {GameText.Get(Units, request.MonthsLeft == 1 ? 4 : 5, "Months")} {GameText.Get(Compliance, 2, "to comply")}";
			row.GetNode<Label>("Stock").Text = $"{_life.StockFor(request)} {Text(isMoney ? 44 : 43)}";
			row.GetNode<Label>("Answer").Text = Text(_life.CanAnswer(request) ? 47 : 48);
			row.Pressed += () => Send(request);
			list.AddChild(row);
		}
	}

	private void Send(ScenarioEvent request)
	{
		if (!_life.CanAnswer(request))
		{
			ConfirmDialog.ShowNotice(this, Question(8), Question(9));
			return;
		}
		ConfirmDialog.Ask(this, Question(6), Question(7), () =>
		{
			_life.Answer(request);
			Refresh();
		});
	}

	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
	private static string Question(int line) => GameText.Get(Questions, line, string.Empty).Trim();
}
