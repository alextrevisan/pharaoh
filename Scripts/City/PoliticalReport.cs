using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The standing of the city in the kingdom, and what Pharaoh and other cities ask for.</summary>
public partial class PoliticalReport : OverseerReport
{
	private const int Texts = 52, FirstOpinion = 22, PointsPerOpinion = 5;
	private const int Units = 8, Questions = 5, Compliance = 12;

	private SavedCity _city;
	private CityLife _life;

	public override void _Ready() => GemScrollBar.Cover(GetNode<ScrollContainer>("Scroll").GetVScrollBar());

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		GetNode<Label>("%None").Text = Text(21);
		Refresh();
	}

	private void Refresh()
	{
		GetNode<Label>("%Rating").Text  = $"{Text(0)} {_city.Kingdom}";
		GetNode<Label>("%Opinion").Text = Text(FirstOpinion + _city.Kingdom / PointsPerOpinion);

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
