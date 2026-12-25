using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The companies of the city, the armies that come for it, and the troops that the kingdom needs.</summary>
public partial class MilitaryReport : OverseerReport
{
	public const int Texts = 51; // section of the game texts
	private const int Companies = 138, FirstKind = 33, FirstMorale = 37, LastMorale = 20, PerMorale = 5;
	private const int Units = 8, Soldier = 46, Company = 48;
	private const int FirstEmblem = 1608, FirstExperience = 736, PerExperience = 20;
	private const int AwayFromFort = 731, InFort = 732, Chosen = 733, NotChosen = 734, NobodyAsks = 735;
	private const int NoThreat = 8, Nobody = 12, Needed = 13, Marching = 14, ComingBack = 15;

	[Export] public PackedScene Row { get; set; }

	/// <summary>The player wants to see where a company is.</summary>
	public event Action<Vector2I> Visited;

	private CityLife _life;

	public override void Show(SavedCity city, CityLife life)
	{
		_life = life;
		Write("%MoraleHeader", GameText.Get(Companies, FirstMorale - 1, string.Empty));
		Write("%CompanyHeader", Text(17));
		Write("%ExperienceHeader", Text(18));
		Write("%GoHeader", Text(1));
		Write("%GoCompanyHeader", Text(2));
		Write("%ReturnHeader", Text(3));
		Write("%FortHeader", Text(4));
		Write("%None", Text(16));
		var dispatch = GetNode<Button>("%Dispatch");
		dispatch.TooltipText = $"{Text(30)} {Text(31)}";
		dispatch.Pressed    += () =>
		{
			_life.SendTroops();
			Refresh();
		};
		Refresh();
	}

	private void Refresh()
	{
		var list = GetNode("%Companies");
		foreach (var old in list.GetChildren())
		{
			list.RemoveChild(old);
			old.QueueFree();
		}
		var companies = _life.Companies;
		bool isNeeded = _life.Battles.Any(each => each.Troops == TroopState.Waiting);
		foreach (var company in companies) list.AddChild(RowOf(company, isNeeded));

		bool canSend = isNeeded && companies.Any(company => company is { IsChosen: true, IsAway: false, Count: > 0 });
		// The header turns into a button.
		GetNode<CanvasItem>("%Dispatch").Visible = canSend;
		Write("%KingdomHeader", Text(canSend ? 30 : 5));
		Write("%ServiceHeader", Text(canSend ? 31 : 6));

		int soldiers = companies.Sum(company => company.Count);
		GetNode<CanvasItem>("%None").Visible     = companies.Count == 0;
		GetNode<CanvasItem>("%Size").Visible     = companies.Count > 0;
		GetNode<CanvasItem>("%SizeMark").Visible = companies.Count > 0;
		Write("%Size", $"{Count(soldiers, Soldier)} {Text(7)}  {Count(companies.Count, Company)}");
		Write("%Threat", Text(NoThreat + (int)_life.Threat));
		Write("%Service", Text(ServiceLine()));
	}

	/// <summary>What the troops of the city do for the kingdom. Those on the way back come first.</summary>
	private int ServiceLine()
	{
		var states = _life.Battles.Select(each => each.Troops).ToArray();
		return states.Any(state => state is TroopState.Winners or TroopState.Latecomers) ? ComingBack
			: states.Contains(TroopState.Away) ? Marching
			: states.Contains(TroopState.Waiting) ? Needed : Nobody;
	}

	private Control RowOf(CompanyOrders company, bool isNeeded)
	{
		var row = Row.Instantiate<Control>();
		row.GetNode<TextureRect>("Emblem").Texture = Image(FirstEmblem + company.Name);
		row.GetNode<Label>("Name").Text     = GameText.Get(Companies, company.Name, string.Empty);
		row.GetNode<Label>("Soldiers").Text = $"{company.Count}  {GameText.Get(Companies, FirstKind + company.Kind switch { SoldierKind.Charioteers => 0, SoldierKind.Infantry => 1, _ => 2 }, string.Empty)}";
		row.GetNode<Label>("Morale").Text   = GameText.Get(Companies, FirstMorale + Math.Clamp(company.Morale / PerMorale, 0, LastMorale), string.Empty);
		row.GetNode<Button>("Experience").Icon = Image(FirstExperience + (company.Experience + PerExperience / 2) / PerExperience);

		var abroad = row.GetNode<Label>("Abroad");
		abroad.Text    = Text(29);
		abroad.Visible = company.IsAway;
		Button visit = row.GetNode<Button>("Visit"), recall = row.GetNode<Button>("Recall"), serve = row.GetNode<Button>("Serve");
		visit.Visible = recall.Visible = serve.Visible = !company.IsAway;
		visit.Pressed += () => Visited?.Invoke(new Vector2I(company.Place.X, company.Place.Y));
		recall.Icon     = Image(company.IsHome ? InFort : AwayFromFort);
		recall.Pressed += () =>
		{
			company.Recall();
			Refresh();
		};
		serve.Icon     = Image(!isNeeded ? NobodyAsks : company.IsChosen ? Chosen : NotChosen);
		serve.Pressed += () =>
		{
			company.IsChosen = isNeeded && !company.IsChosen;
			Refresh();
		};
		return row;
	}

	private static Texture2D Image(int number) => GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{number}.png");
	private static string Count(int count, int unit) => $"{count} {GameText.Get(Units, count == 1 ? unit : unit + 1, string.Empty)}";
	private void Write(string path, string text) => GetNode<Label>(path).Text = text;
	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
