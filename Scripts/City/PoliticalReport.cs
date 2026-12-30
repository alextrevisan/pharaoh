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
	private static readonly TextSection Texts = new(52);
	private static readonly TextSection Questions = new(5);
	private const int FirstOpinion = 22, PointsPerOpinion = 5;
	private const int Units = 8, Compliance = 12, Ranks = 32, FirstSalary = 4;

	/// <summary>Money went to the city.</summary>
	public event Action Paid;

	private SavedCity _city;
	private CityLife _life;

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		GetNode<Label>("%None").Text = Texts[21];
		GetNode<Label>("%NoMansion").Text = Texts[78];
		SetUp("%Gift", 49, 133, "gift_dialog");
		SetUp("%Donate", 2, 96, "donation_dialog");
		SetUp("%Salary", 15, 97, "salary_dialog");
		Refresh();
	}

	private void SetUp(string path, int text, int tip, string dialog)
	{
		var button = GetNode<Button>(path);
		button.Text     = Texts[text];
		button.TooltipText = GameText.Get(68, tip, string.Empty);
		button.Pressed += () => FamilyDialog.Open(dialog, this, _city.Family, () =>
		{
			Refresh();
			Paid?.Invoke();
		});
	}

	private void Refresh()
	{
		GetNode<Label>("%Rating").Text  = $"{Texts[0]} {_city.Ratings.Kingdom}";
		GetNode<Label>("%Opinion").Text = Texts[FirstOpinion + _city.Ratings.Kingdom / PointsPerOpinion];

		var family = _city.Family;
		GetNode<Label>("%Rank").Text    = GameText.Get(Ranks, family.Rank, string.Empty);
		GetNode<Label>("%Savings").Text = $"{Texts[1]} {Numbers.Of(family.Savings)} {GameText.Get(6, 0, "Db")}";
		GetNode<Label>("%Stolen").Text  = $"{Numbers.Of(family.StolenThisYear)} {Texts[79]}";
		GetNode<CanvasItem>("%Stolen").Visible = family.StolenThisYear > 0;
		GetNode<Button>("%Salary").Text     = $"{Texts[FirstSalary + family.SalaryRank]} {family.Salary} {Texts[3]}";
		GetNode<Button>("%Salary").Visible  = family.HasMansion;
		GetNode<CanvasItem>("%NoMansion").Visible = !family.HasMansion;

		var list = GetNode("%Requests");
		foreach (var old in list.GetChildren())
		{
			list.RemoveChild(old);
			old.QueueFree();
		}
		var requests = _life.Records.Requests;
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
			row.GetNode<Label>("Stock").Text = $"{_life.Records.StockFor(request)} {Texts[isMoney ? 44 : 43]}";
			row.GetNode<Label>("Answer").Text = Texts[_life.Records.CanAnswer(request) ? 47 : 48];
			row.Pressed += () => Send(request);
			list.AddChild(row);
		}
	}

	private void Send(ScenarioEvent request)
	{
		if (!_life.Records.CanAnswer(request))
		{
			ConfirmDialog.ShowNotice(this, Questions[8], Questions[9]);
			return;
		}
		ConfirmDialog.Ask(this, Questions[6], Questions[7], () =>
		{
			_life.Commands.Answer(request);
			Refresh();
		});
	}
}
