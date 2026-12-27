using System;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>How a company is, and the orders it may take. The right button or the check mark closes it.</summary>
public partial class CompanyPanel : Control
{
	private const int Companies = 138; // section of the game texts
	internal const int SoldiersLabel = 23, HealthLabel = 24, ExperienceLabel = 25, FirstHealth = 26, FirstKind = 33, MoraleLabel = 36, FirstMorale = 37,
		ReturnLabel = 58, Cursed = 59, FirstRank = 60, NobodyYet = 10, ReturnText = 22;
	private const int Healths = 7, Morales = 21, Ranks = 6, PerMorale = 5;

	// Each order with the line of its name. The next line describes it.
	internal static readonly (Formation Formation, int Line)[] Orders =
		[(Formation.Column, 12), (Formation.LooseRow, 14), (Formation.Nearby, 16), (Formation.MopUp, 18), (Formation.Charge, 20)];

	private CompanyOrders _company;
	private Action _onMove;

	public void Open(CompanyOrders company, Action onMove)
	{
		(_company, _onMove) = (company, onMove);
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GetNode<Label>("%Title").Text = Text(company.Name).Trim('"');
		var list = GetNode("%Orders");
		foreach (var (formation, line) in Orders)
		{
			var button = GetNode<Button>("%Order").Duplicate() as Button;
			button!.Name    = formation.ToString();
			button.Text     = Text(line);
			button.Visible  = true;
			button.Pressed += () =>
			{
				_company.Form(formation);
				Refresh();
			};
			list.AddChild(button);
		}
		var recall = GetNode<Button>("%Recall");
		recall.Text         = Text(ReturnLabel);
		recall.TooltipText  = Text(ReturnText);
		recall.Pressed     += () =>
		{
			_company.Recall();
			QueueFree();
		};
		GetNode<BaseButton>("%Move").Pressed += () =>
		{
			QueueFree();
			_onMove();
		};
		Refresh();
	}

	private void Refresh()
	{
		bool hasSoldiers = _company.Count > 0;
		Show("%Soldiers", $"{Text(SoldiersLabel)}  {_company.Count}  {KindOf(_company)}");
		Show("%Health", $"{Text(HealthLabel)}  {HealthOf(_company)}");
		Show("%Morale", $"{Text(MoraleLabel)}  {MoraleOf(_company)}");
		Show("%Experience", $"{Text(ExperienceLabel)}  {ExperienceOf(_company)}");
		GetNode<Control>("%Orders").Visible = hasSoldiers;
		GetNode<BaseButton>("%Move").Visible = hasSoldiers && !_company.IsCursed && !_company.IsAway;
		GetNode<BaseButton>("%Recall").Visible = hasSoldiers && !_company.IsHome && !_company.IsAway;
		int current = Orders.FirstOrDefault(each => each.Formation == Simplify(_company.Formation)).Line;
		foreach (var (formation, _) in Orders)
			GetNode<Button>($"%Orders/{formation}").SetPressedNoSignal(formation == Simplify(_company.Formation));
		Show("%About", _company.IsCursed ? Text(Cursed) : !hasSoldiers ? Text(NobodyYet) : current > 0 ? Text(current + 1) : string.Empty);
	}

	/// <summary>The lines may go either way across the map.</summary>
	internal static Formation Simplify(Formation formation) => formation switch
	{
		Formation.Row         => Formation.Column,
		Formation.LooseColumn => Formation.LooseRow,
		_                     => formation,
	};

	internal static string KindOf(CompanyOrders company)       => Text(FirstKind + company.Kind switch { SoldierKind.Charioteers => 0, SoldierKind.Infantry => 1, _ => 2 });
	internal static string HealthOf(CompanyOrders company)     => Text(FirstHealth + Tier(100 - company.Health, Healths));
	internal static string MoraleOf(CompanyOrders company)     => Text(FirstMorale + Math.Clamp(company.Morale / PerMorale, 0, Morales - 1));
	internal static string ExperienceOf(CompanyOrders company) => Text(FirstRank + Tier(company.Experience, Ranks));

	private static int Tier(int percent, int count) => Math.Clamp(percent * count / 101, 0, count - 1);

	private void Show(string path, string text) => GetNode<Label>(path).Text = text;

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}

	internal static string Text(int line) => GameText.Get(Companies, line, string.Empty).Trim();
}
