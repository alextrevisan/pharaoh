using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>How a company is, and the orders it may take, each with its picture. The right button or the check mark closes it.</summary>
public partial class CompanyPanel : Control
{
	private const int Companies = 138; // section of the game texts
	internal const int SoldiersLabel = 23, HealthLabel = 24, ExperienceLabel = 25, FirstHealth = 26, FirstKind = 33, MoraleLabel = 36, FirstMorale = 37,
		ReturnLabel = 58, Cursed = 59, FirstRank = 60, NobodyYet = 10, ReturnText = 22;
	internal const string GoBackLabel = "Return to position";
	private const int Morales = 21, Ranks = 6, PerMorale = 5;
	private static readonly int[] MostHurt = [0, 20, 40, 55, 70, 90]; // for each word about the health but the last

	// The orders of each kind of soldier, in the order they come, and the chariots that rest.
	private const string Pictures = "vfs://Pharaoh_Unloaded.sg3/";
	private const int OfInfantry = 259, OfArchers = 265, OfChariots = 271, WindedChariots = 277;

	public event Action HelpAsked;

	private CityLife _life;
	private CompanyOrders _company;

	public void Open(CityLife life, CompanyOrders company)
	{
		(_life, _company) = (life, company);
		GetNode<BaseButton>("%Close").Pressed += QueueFree;
		GetNode<BaseButton>("%Help").Pressed  += () => HelpAsked?.Invoke();
		Show("%Title", Text(company.Name));
		for (int i = 0; i < company.Orders.Count; i++)
		{
			var button = ButtonOf(i);
			var order  = company.Orders[i];
			button.MouseEntered += () => About(order);
			button.MouseExited  += () => About(_company.Order);
			button.Pressed      += () =>
			{
				_company.Form(order);
				Refresh();
			};
		}
		OnPressed("%Recall", () => Turn([_company]));
		OnPressed("%RecallAll", () => Turn(_life.Companies));
		ShowStandard();
		Refresh();
	}

	private void OnPressed(string path, Action run) => GetNode<BaseButton>(path).Pressed += () =>
	{
		run();
		QueueFree();
	};

	private static bool IsOut(CompanyOrders company) => company is { IsAway: false, IsHome: false, Count: > 0 };

	/// <summary>Calls back those that are out of their forts or, if there are none, sends them where they were.</summary>
	private static void Turn(IReadOnlyList<CompanyOrders> companies)
	{
		bool isBack = companies.Any(IsOut);
		foreach (var each in companies)
		{
			if (!isBack) each.GoBack();
			else if (IsOut(each)) each.Recall();
		}
	}

	private void ShowTurn(string path, IReadOnlyList<CompanyOrders> companies, string back, string again)
	{
		bool isBack = companies.Any(IsOut), isAgain = !isBack && companies.Any(each => each.CanGoBack);
		var button  = GetNode<Button>(path);
		button.Text        = isAgain ? again : back;
		button.TooltipText = isAgain ? string.Empty : Text(ReturnText);
		button.Disabled    = !isBack && !isAgain;
	}

	private Button ButtonOf(int order) => GetNode("%Orders").GetChild<Button>(order);

	private void ShowStandard()
	{
		var standard = _company.Standard;
		// In a ship there is only the emblem.
		bool hasFlag = standard.Flag != 0;
		foreach (var (path, image) in new[] { ("%Emblem", hasFlag ? standard.Emblem : standard.Pole), ("%Flag", standard.Flag), ("%Pole", hasFlag ? standard.Pole : 0), ("%Badge", standard.Badge) })
			GetNode<TextureRect>(path).Texture = image == 0 ? null : GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{image}.png");
	}

	private void Refresh()
	{
		bool hasSoldiers = _company.Count > 0;
		foreach (var (path, line, value) in new[]
		{
			("%Soldiers", SoldiersLabel, $"{_company.Count}  {KindOf(_company)}"), ("%Health", HealthLabel, HealthOf(_company)),
			("%Experience", ExperienceLabel, ExperienceOf(_company)), ("%Morale", MoraleLabel, MoraleOf(_company)),
		})
		{
			Show(path + "Label", Text(line));
			Show(path, value);
		}
		GetNode<Control>("%Orders").Visible = hasSoldiers && !_company.IsAway;
		for (int i = 0; i < _company.Orders.Count; i++) ShowOrder(ButtonOf(i), _company, i);
		About(_company.Order);
		Show("%State", _company.IsAway ? MilitaryReport.Text(MilitaryReport.Abroad) : _company.IsCursed ? Text(Cursed) : string.Empty);

		ShowTurn("%Recall", [_company], Text(ReturnLabel), GoBackLabel);
		ShowTurn("%RecallAll", _life.Companies, GameText.Own("Recall all companies"), GameText.Own("Send all out again"));
	}

	private void About(Formation order)
	{
		bool hasSoldiers = _company.Count > 0;
		Show("%OrderName", hasSoldiers ? Text(LineOf(order)) : string.Empty);
		Show("%About", Text(hasSoldiers ? LineOf(order) + 1 : NobodyYet));
	}

	/// <summary>Line of the name of an order. The next line describes it.</summary>
	private static int LineOf(Formation order) => order switch
	{
		Formation.Column   => 12,
		Formation.LooseRow => 14,
		Formation.MopUp    => 18,
		Formation.Charge   => 20,
		_                  => 16,
	};

	/// <summary>Makes a button show one of the orders that a company may take, and whether it is the one it has.</summary>
	internal static void ShowOrder(Button button, CompanyOrders company, int number)
	{
		var order    = company.Orders[number];
		bool canTake = company.CanTake(order);
		int picture  = !canTake ? WindedChariots : number + company.Kind switch
		{
			SoldierKind.Archers     => OfArchers,
			SoldierKind.Charioteers => OfChariots,
			_                       => OfInfantry,
		};
		button.Icon        = GD.Load<Texture2D>($"{Pictures}{picture}.png");
		button.Disabled    = !canTake;
		button.TooltipText = Text(LineOf(order));
		button.SetPressedNoSignal(order == company.Order);
	}

	internal static string KindOf(CompanyOrders company)       => Text(FirstKind + company.Kind switch { SoldierKind.Charioteers => 0, SoldierKind.Infantry => 1, _ => 2 });
	internal static string HealthOf(CompanyOrders company)     => Text(FirstHealth + MostHurt.Count(most => 100 - company.Health > most));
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
