using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>The companies or the warships of the city, the armies that come for it, and the troops that the kingdom needs.</summary>
public partial class MilitaryReport : OverseerReport
{
	internal static readonly TextSection Texts = new(51);
	private const int Companies = 138, FirstKind = 33, FirstMorale = 37, LastMorale = 20, PerMorale = 5;
	internal const int Abroad = 29;
	private const int Units = 8, Soldier = 46, Company = 48;
	private const int FirstEmblem = 1608, FirstExperience = 736, PerExperience = 20;
	private const int AwayFromFort = 731, InFort = 732, Chosen = 733, NotChosen = 734, NobodyAsks = 735;
	private const int NoThreat = 8, Nobody = 12, Needed = 13, Marching = 14, ComingBack = 15;
	private const int NavyNeeded = 26, Sailing = 27, SailingBack = 28, And = 32;
	private const int NavyTitle = 19, WarshipLine = 20, ToWharf = 21, Hull = 22, Strength = 23, Crew = 24, NoWarships = 25;
	private const int FirstEmblemInShip = 1618, WarshipEmblem = 1628, ToArmy = 1629, ToNavy = 1630, Warship = 50, Transport = 58;
	private const int Tips = 68, ToArmyTip = 143, ToNavyTip = 144;
	private const int Problems = 5, NeedsShip = 36, NeedsLand = 38, NobodyNeeded = 40;

	[Export] public PackedScene Row { get; set; }
	[Export] public PackedScene ShipRow { get; set; }

	/// <summary>The player wants to see where a company is.</summary>
	public event Action<Vector2I> Visited;

	private CityLife _life;
	private bool _isNavy;

	/// <summary>The other half of the report came up, with another title.</summary>
	public event Action<string> Titled;

	public override void Show(SavedCity city, CityLife life)
	{
		_life = life;
		this.Write("%MoraleHeader", GameText.Get(Companies, FirstMorale - 1, string.Empty));
		this.Write("%CompanyHeader", Texts[17]);
		this.Write("%ExperienceHeader", Texts[18]);
		this.Write("%GoHeader", Texts[1]);
		this.Write("%ReturnHeader", Texts[3]);
		this.Write("%GoCompanyHeader", Texts[2]);
		this.Write("%FortHeader", Texts[4]);
		this.Write("%WarshipHeader", Texts[WarshipLine]);
		this.Write("%NavyReturnHeader", Texts[3]);
		this.Write("%WharfHeader", Texts[ToWharf]);
		this.Write("%HullHeader", Texts[Hull]);
		this.Write("%StrengthHeader", Texts[Strength]);
		this.Write("%CrewHeader", Texts[Crew]);
		GetNode<BaseButton>("%Other").Pressed += () =>
		{
			_isNavy = !_isNavy;
			Refresh();
		};
		var dispatch = GetNode<Button>("%Dispatch");
		dispatch.TooltipText = $"{Texts[30]} {Texts[31]}";
		dispatch.Pressed    += () =>
		{
			_life.Commands.SendTroops();
			Refresh();
		};
		Refresh();
	}

	private void Refresh()
	{
		foreach (string list in new[] { "%Companies", "%Warships" })
			foreach (var old in GetNode(list).GetChildren())
			{
				GetNode(list).RemoveChild(old);
				old.QueueFree();
			}
		var companies = _life.Records.Companies;
		var warships  = _life.Records.Warships;
		foreach (var company in companies) GetNode("%Companies").AddChild(RowOf(company));
		foreach (var warship in warships) GetNode("%Warships").AddChild(RowOf(warship));

		foreach (string part in new[] { "%Companies", "%ArmyHeaders" }) GetNode<CanvasItem>(part).Visible = !_isNavy;
		foreach (string part in new[] { "%Warships", "%NavyHeaders" }) GetNode<CanvasItem>(part).Visible = _isNavy;
		var other = GetNode<Button>("%Other");
		other.Icon        = Image(_isNavy ? ToArmy : ToNavy);
		other.TooltipText = GameText.Get(Tips, _isNavy ? ToArmyTip : ToNavyTip, string.Empty);
		Titled?.Invoke(Texts[_isNavy ? NavyTitle : 0]);

		bool canSend = _life.Records.AreTroopsNeeded(isBySea: false) && companies.Any(company => company is { IsChosen: true, IsAboard: false, IsAway: false, Count: > 0 })
			|| _life.Records.AreTroopsNeeded(isBySea: true) && (companies.Any(company => company is { IsChosen: true, IsAboard: true, IsAway: false, Count: > 0 })
				|| warships.Any(ship => ship is { IsChosen: true, IsAway: false }));
		// The header turns into a button.
		GetNode<CanvasItem>("%Dispatch").Visible = canSend;
		this.Write("%KingdomHeader", Texts[canSend ? 30 : 5]);
		this.Write("%ServiceHeader", Texts[canSend ? 31 : 6]);

		int count = _isNavy ? warships.Count : companies.Count, transports = _life.Records.TransportCount;
		GetNode<CanvasItem>("%None").Visible     = count == 0;
		GetNode<CanvasItem>("%Size").Visible     = count > 0;
		GetNode<CanvasItem>("%SizeMark").Visible = count > 0;
		this.Write("%None", Texts[_isNavy ? NoWarships : 16]);
		this.Write("%Size", !_isNavy ? $"{Count(companies.Sum(company => company.Count), Soldier)} {Texts[7]}  {Count(count, Company)}"
			: transports == 0 ? Count(count, Warship) : $"{Count(count, Warship)} {Texts[And]} {Count(transports, Transport)}");
		this.Write("%Threat", Texts[NoThreat + (int)_life.Records.Threat]);
		this.Write("%Service", Texts[ServiceLine()]);
	}

	/// <summary>What the troops of the city do for the kingdom. Those on the way back come first, and those on land before those at sea.</summary>
	private int ServiceLine()
	{
		var battles = _life.Records.Battles.Select(each => (each.Troops, IsBySea: _life.Records.IsBySea(each))).ToArray();
		foreach (var (states, onLand, atSea) in new[]
		{
			(new[] { TroopState.Winners, TroopState.Latecomers }, ComingBack, SailingBack),
			([TroopState.Away], Marching, Sailing),
			([TroopState.Waiting], Needed, NavyNeeded),
		})
			foreach (bool isBySea in new[] { false, true })
				if (battles.Any(each => each.IsBySea == isBySea && states.Contains(each.Troops))) return isBySea ? atSea : onLand;
		return Nobody;
	}

	private Control RowOf(CompanyOrders company)
	{
		bool isNeeded = _life.Records.AreTroopsNeeded(company.IsAboard);
		var row = Row.Instantiate<Control>();
		row.GetNode<TextureRect>("Emblem").Texture = EmblemOf(company);
		row.GetNode<Label>("Name").Text     = GameText.Get(Companies, company.Name, string.Empty);
		row.GetNode<Label>("Soldiers").Text = $"{company.Count}  {GameText.Get(Companies, FirstKind + company.Kind switch { SoldierKind.Charioteers => 0, SoldierKind.Infantry => 1, _ => 2 }, string.Empty)}";
		row.GetNode<Label>("Morale").Text   = GameText.Get(Companies, FirstMorale + Math.Clamp(company.Morale / PerMorale, 0, LastMorale), string.Empty);
		row.GetNode<Button>("Experience").Icon = Image(FirstExperience + (company.Experience + PerExperience / 2) / PerExperience);

		var abroad = row.GetNode<Label>("Abroad");
		abroad.Text    = Texts[29];
		abroad.Visible = company.IsAway;
		Button visit = row.GetNode<Button>("Visit"), recall = row.GetNode<Button>("Recall"), serve = row.GetNode<Button>("Serve");
		visit.Visible = recall.Visible = serve.Visible = !company.IsAway;
		visit.Pressed += () => Visited?.Invoke(new Vector2I(company.Place.X, company.Place.Y));
		recall.Icon     = FortIcon(company.IsHome);
		recall.Pressed += () =>
		{
			company.Recall();
			Refresh();
		};
		serve.Icon     = ServiceIcon(isNeeded, company.IsChosen);
		serve.Pressed += () =>
		{
			if (!isNeeded) Refuse(company.IsAboard);
			company.IsChosen = isNeeded && !company.IsChosen;
			Refresh();
		};
		return row;
	}

	private Control RowOf(ShipOrders ship)
	{
		bool isNeeded = _life.Records.AreTroopsNeeded(isBySea: true);
		var row = ShipRow.Instantiate<Control>();
		row.GetNode<TextureRect>("Emblem").Texture = Image(WarshipEmblem);
		row.GetNode<Label>("Name").Text = Texts[WarshipLine];
		row.GetNode<Label>("Crew").Text = ShipPanel.FatigueOf(ship);
		row.GetNode<Label>("Hull").Text = ShipPanel.HullOf(ship);

		var abroad = row.GetNode<Label>("Abroad");
		abroad.Text    = Texts[29];
		abroad.Visible = ship.IsAway;
		Button visit = row.GetNode<Button>("Visit"), recall = row.GetNode<Button>("Recall"), serve = row.GetNode<Button>("Serve");
		visit.Visible = recall.Visible = serve.Visible = !ship.IsAway;
		visit.Pressed += () => Visited?.Invoke(new Vector2I(ship.Place.X, ship.Place.Y));
		recall.Icon     = FortIcon(ship.IsBoundHome);
		recall.Pressed += () =>
		{
			ship.Give(ShipOrder.Return);
			Refresh();
		};
		serve.Icon     = ServiceIcon(isNeeded, ship.IsChosen);
		serve.Pressed += () =>
		{
			if (!isNeeded) Refuse(isBySea: true);
			ship.IsChosen = isNeeded && !ship.IsChosen;
			Refresh();
		};
		return row;
	}

	/// <summary>Tells why these cannot go: the kingdom needs those that travel in the other way, or nobody at all.</summary>
	private void Refuse(bool isBySea) => Refuse(this, _life, isBySea);

	internal static void Refuse(Node parent, CityLife life, bool isBySea)
	{
		int line = !life.Records.AreTroopsNeeded(!isBySea) ? NobodyNeeded : isBySea ? NeedsLand : NeedsShip;
		ConfirmDialog.ShowNotice(parent, GameText.Get(Problems, line, string.Empty), GameText.Get(Problems, line + 1, string.Empty));
	}

	internal static Texture2D EmblemOf(CompanyOrders company) => Image((company.IsAboard ? FirstEmblemInShip : FirstEmblem) + company.Name);
	internal static Texture2D FortIcon(bool isHome)           => Image(isHome ? InFort : AwayFromFort);
	internal static Texture2D ServiceIcon(bool isNeeded, bool isChosen) => Image(!isNeeded ? NobodyAsks : isChosen ? Chosen : NotChosen);

	private static Texture2D Image(int number) => GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{number}.png");
	private static string Count(int count, int unit) => $"{count} {GameText.Get(Units, count == 1 ? unit : unit + 1, string.Empty)}";
}
