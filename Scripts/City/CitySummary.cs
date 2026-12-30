using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// What matters of the city, under the buttons of the control panel. The original does not have it. The title of each part
/// leads to its overseer, and the parts that do not fit in the window are left out, from the last one.
/// </summary>
public partial class CitySummary : PanelContainer
{
	private const int Units = 8, Months = 4, FirstMood = 20, LastMood = 30, MoodsPerWord = 10, FewMonths = 3;
	private const int Ratings = 53, Chief = 61, FirstThreat = 171;
	private const string Usual = "WhiteLabel", Bad = "YellowLabel";

	/// <summary>By its place in the menu.</summary>
	public event Action<int> OverseerAsked;
	/// <summary>There is enough of what a request asks for, and the player wants to send it.</summary>
	public event Action<ScenarioEvent> SendAsked;
	public event Action PauseAsked;
	/// <summary>One step faster, or slower.</summary>
	public event Action<int> SpeedAsked;

	/// <summary>The bar at the top has the ratings, which are left out here.</summary>
	public Func<bool> AreRatingsAbove { private get; set; } = () => false;

	[Export] public PackedScene Request { get; set; }
	[Export] public Texture2D PauseIcon { get; set; }
	[Export] public Texture2D ResumeIcon { get; set; }

	public bool IsPaused
	{
		set
		{
			GetNode<TextureButton>("%Pause").TextureNormal = value ? ResumeIcon : PauseIcon;
			GetNode<Control>("%Pause").TooltipText = value ? GameText.Own("Continue (P)") : GameText.Own("Pause (P)");
		}
	}

	private SavedCity _city;
	private CityLife _life;
	private IReadOnlyList<ScenarioEvent> _requests = []; // one for each row

	public override void _Ready()
	{
		Visible = false;
		SetUp("%Employment", GameText.Get(Chief, 3, "Employment"), Overseers.Workers);
		SetUp("%Threats", GameText.Get(Chief, 10, "Military"), Overseers.Military);
		SetUp("%Gods", GameText.Get(Chief, 7, "Religion"), Overseers.Temples);
		SetUp("%Asked", GameText.Get(52, 20, "Current requests"), Overseers.Political);
		SetUp("%Standing", GameText.Get(Ratings, 0, "Ratings"), Overseers.Ratings);
		GetNode<Label>("%Speed").Text = GameText.Get(45, 2, "Game speed");
		GetNode<BaseButton>("%Slower").Pressed += () => SpeedAsked?.Invoke(-1);
		GetNode<BaseButton>("%Faster").Pressed += () => SpeedAsked?.Invoke(1);
		GetNode<BaseButton>("%Pause").Pressed  += () => PauseAsked?.Invoke();
		GetNode<Timer>("%Clock").Timeout       += Refresh;
		GetParent<Control>().Resized           += Refresh;
		IsPaused = false;
	}

	private void SetUp(string path, string text, int overseer)
	{
		var title = GetNode<Button>(path);
		title.Text     = text.Trim();
		title.Pressed += () => OverseerAsked?.Invoke(overseer);
	}

	public void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		Refresh();
	}

	public void Refresh()
	{
		Visible = _city != null && SettingsManager.Instance.ShowsSummary;
		if (!IsVisibleInTree()) return;

		Write("%SpeedValue", $"{SettingsManager.Instance.GameSpeed}%");
		ShowEmployment();
		var threat = _life.Records.Threat;
		Write("%ThreatsValue", GameText.Get(Chief, FirstThreat + threat switch { Threat.None => 0, Threat.Coming => 1, Threat.Here => 2, _ => 3 }, string.Empty), threat != Threat.None);
		ShowGods();
		ShowRequests();
		ShowRatings();
		Fit();
	}

	private void ShowEmployment()
	{
		int missing = _city.Workforce.Missing;
		Write("%EmploymentValue", $"{_city.Workforce.Unemployment}% ({_city.Workforce.Unemployed - missing})", missing > 0);
		GetNode<Control>("%EmploymentValue").TooltipText = GameText.Own("Unemployed: {0}\nWorkers missing: {1}", _city.Workforce.Unemployed, missing);
	}

	private void ShowGods()
	{
		var known = _life.Records.Worship.Select((standing, god) => (Standing: standing, God: god)).Where(each => each.Standing.Role != 0).ToArray();
		int angry = known.Count(each => each.Standing.Anger > 0);
		Write("%Angry", angry.ToString(), angry > 0);
		Write("%Kind", known.Count(each => each.Standing.Kindness > 0).ToString());
		GetNode<Control>("%Feelings").TooltipText = string.Join("\n", known.Select(each =>
			$"{GameText.Get(157, each.God, string.Empty).Trim()}: {GameText.Get(59, Math.Min(LastMood, FirstMood + each.Standing.Mood / MoodsPerWord), string.Empty).Trim()}"));
	}

	private void ShowRatings()
	{
		var goals = _city.Scenario;
		Fill("%Culture", GameText.Get(Ratings, 1, "Culture"), _city.Ratings.Culture, goals.Culture);
		Fill("%Prosperity", GameText.Get(Ratings, 2, "Prosperity"), _city.Ratings.Prosperity, goals.Prosperity);
		Fill("%Monument", GameText.Get(Ratings, 3, "Monument"), _city.Ratings.Monument, goals.Monument);
		Fill("%Kingdom", GameText.Get(Ratings, 4, "Kingdom"), _city.Ratings.Kingdom, goals.Kingdom);
		Fill("%People", GameText.Get(6, 1, "Pop"), _city.Population, goals.Population);
		Write("%Room", GameText.Own("Room for {0}", _city.People.Room), _city.People.Room < _city.Workforce.Missing);

		void Fill(string path, string name, int value, int? goal)
		{
			int least = goals.OpenPlay ? 0 : goal ?? 0;
			var row   = GetNode(path);
			row.GetNode<Label>("Name").Text = name.Trim();
			var label = row.GetNode<Label>("Value");
			label.Text = least > 0 ? $"{value}/{least}" : value.ToString();
			label.ThemeTypeVariation = value < least ? Bad : Usual;
		}
	}

	/// <summary>The most urgent ones first. The rows stay from one time to the next, so that nothing gets in the way of a click.</summary>
	private void ShowRequests()
	{
		_requests = _life.Records.Battles.Where(each => each.Troops == TroopState.Waiting).Concat(_life.Records.Requests).OrderBy(MonthsOf).ToArray();
		var rows = GetNode("%Requests");
		while (rows.GetChildCount() < _requests.Count)
		{
			var row   = Request.Instantiate<Control>();
			int index = rows.GetChildCount();
			row.GetNode<Button>("Answer").Pressed += () => Answer(index);
			rows.AddChild(row);
		}
		GetNode<CanvasItem>("%None").Visible = _requests.Count == 0;
		Write("%None", GameText.Get(44, 19, "No requests"));
		for (int i = 0; i < _requests.Count; i++) Fill(rows.GetChild(i), _requests[i]);
	}

	private int MonthsOf(ScenarioEvent request) => request.IsForTroops ? _life.Records.MonthsToLeave(request) : request.MonthsLeft;

	private void Fill(Node row, ScenarioEvent request)
	{
		int months  = MonthsOf(request);
		bool isDone = request.IsForTroops || _life.Records.CanAnswer(request);
		var amount  = row.GetNode<Label>("What/Amount");
		var time    = row.GetNode<Label>("Time");
		var answer  = row.GetNode<Button>("Answer");
		row.GetNode<TextureRect>("What/Icon").Texture = CommerceReport.IconOf(request.IsForTroops ? BuildingCatalog.Weapons : request.Item);
		amount.Text = request.IsForTroops ? GameText.Get(50, 9, "Military") : StockText(request);
		amount.TooltipText = request.IsForTroops ? GameText.Get(Chief, 175, string.Empty) : CommerceReport.NameOf(request.Item);
		amount.ThemeTypeVariation = isDone ? Usual : Bad;
		time.Text = $"{months} {GameText.Get(Units, months == 1 ? Months : Months + 1, "Months")}";
		time.ThemeTypeVariation = months <= FewMonths ? Bad : Usual;

		bool isMoney = request.Item == EventItems.Deben, isKept = !request.IsForTroops && !isMoney && _city.Commerce.IsStockpiled(request.Item);
		answer.Text        = request.IsForTroops ? GameText.Own("Send troops") : isDone || isMoney ? GameText.Own("Send") : isKept ? GameText.Own("Stop storing") : GameText.Own("Stockpile");
		answer.TooltipText = isDone || isMoney ? string.Empty : isKept ? GameText.Own("Let the city use and trade it again") : GameText.Own("Nobody uses or trades it, until there is enough to send");
		answer.Disabled    = isMoney && !isDone;
	}

	/// <summary>What there is of what is asked for, both counted in the same way.</summary>
	private string StockText(ScenarioEvent request)
	{
		int asked = EventTexts.AmountOf(request.Item, request.Amount), stock = _life.Records.StockFor(request);
		if (request.Item == EventItems.Deben) return $"{stock}/{asked} {GameText.Get(6, 0, "Db")}"; // it has the icon of gold
		return $"{(asked == request.Amount ? stock / Commerce.Load : stock)}/{asked}";
	}

	private void Answer(int index)
	{
		if (index >= _requests.Count) return;
		var request = _requests[index];
		if (request.IsForTroops) OverseerAsked?.Invoke(Overseers.Military);
		else if (_life.Records.CanAnswer(request)) SendAsked?.Invoke(request);
		else if (request.Item != EventItems.Deben) _city.Commerce.SetStockpiled(request.Item, !_city.Commerce.IsStockpiled(request.Item));
		Refresh();
	}

	/// <summary>Shows the parts that fit, with one request at first and then as many as there is still room for.</summary>
	private void Fit()
	{
		var parts = GetNode<BoxContainer>("%Parts");
		var rows  = GetNode("%Requests").GetChildren().Cast<Control>().ToArray();
		float gap = parts.GetThemeConstant("separation");
		float left = GetParent<Control>().Size.Y - OffsetTop - GetThemeStylebox("panel").GetMinimumSize().Y;
		for (int i = 0; i < rows.Length; i++) rows[i].Visible = i == 0 && _requests.Count > 0;

		var repeated = AreRatingsAbove() ? GetNode<Control>("%Standing").GetParent<Control>() : null;
		bool fits = true;
		foreach (var part in parts.GetChildren().Cast<Control>())
		{
			if (part == repeated)
			{
				part.Visible = false;
				continue;
			}
			float height = part.GetCombinedMinimumSize().Y;
			fits = fits && height <= left;
			part.Visible = fits;
			if (fits) left -= height + gap;
		}
		for (int i = 1; i < _requests.Count && fits; i++)
		{
			float height = rows[i].GetCombinedMinimumSize().Y;
			if (height > left) break;
			rows[i].Visible = true;
			left -= height + gap;
		}
		Visible = parts.GetChild<Control>(0).Visible;
		ResetSize();
	}

	private void Write(string path, string text, bool isBad = false)
	{
		var label = GetNode<Label>(path);
		(label.Text, label.ThemeTypeVariation) = (text.Trim(), isBad ? Bad : Usual);
	}
}
