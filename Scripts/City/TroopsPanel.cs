using System;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// A company in the control panel, in place of the buttons of the buildings, to command it while time goes on. The original
/// does not have it.
/// </summary>
public partial class TroopsPanel : PanelContainer
{
	private const int GoTip = 1, ReturnTip = 3, ServeTip = 5; // each goes on in the next line
	private const string Usual = "WhiteLabel", Bad = "YellowLabel";
	private const int Low = 50;
	private const float OrderWidth = 128, TwoLines = 34;

	/// <summary>The player wants to say where this company goes.</summary>
	public event Action<CompanyOrders> Chosen;
	/// <summary>The player wants to see where the company is.</summary>
	public event Action<Vector2I> Visited;
	/// <summary>The troops that the kingdom needs do not go by land.</summary>
	public event Action Refused;
	public event Action Closed;

	private CityLife _life;
	private CompanyOrders _company;

	public override void _Ready()
	{
		Visible = false;
		foreach (var (formation, line) in CompanyPanel.Orders)
		{
			var button = (Button)GetNode<Button>("%Order").Duplicate();
			button.UniqueNameInOwner = false;
			button.Name        = formation.ToString();
			button.Text        = CompanyPanel.Text(line);
			button.TooltipText = CompanyPanel.Text(line + 1);
			button.Visible     = true;
			if (button.GetThemeFont("font").GetStringSize(button.Text, fontSize: button.GetThemeFontSize("font_size")).X > OrderWidth) button.CustomMinimumSize = new Vector2(0, TwoLines);
			OnPressed(button, () => _company.Form(formation));
			GetNode("%Orders").AddChild(button);
		}
		foreach (var (path, line) in new[] { ("%Visit", GoTip), ("%Recall", ReturnTip), ("%Serve", ServeTip) })
			GetNode<Control>(path).TooltipText = $"{MilitaryReport.Text(line)} {MilitaryReport.Text(line + 1)}";
		OnPressed(GetNode<BaseButton>("%Previous"), () => Turn(-1));
		OnPressed(GetNode<BaseButton>("%Next"), () => Turn(1));
		OnPressed(GetNode<BaseButton>("%Move"), () => Chosen?.Invoke(_company));
		OnPressed(GetNode<BaseButton>("%Visit"), () => Visited?.Invoke(new Vector2I(_company.Place.X, _company.Place.Y)));
		OnPressed(GetNode<BaseButton>("%Recall"), () => _company.Recall());
		OnPressed(GetNode<BaseButton>("%Serve"), Serve);
		GetNode<BaseButton>("%Close").Pressed += Close;
		GetNode<Timer>("%Clock").Timeout      += Refresh;
	}

	private void OnPressed(BaseButton button, Action run) => button.Pressed += () =>
	{
		run();
		Refresh();
	};

	public void Open(CityLife life, CompanyOrders company)
	{
		(_life, _company) = (life, company);
		Visible = true;
		Refresh();
	}

	public void Close()
	{
		if (!Visible) return;
		Visible = false;
		Closed?.Invoke();
	}

	/// <summary>The one before or after, which waits for orders if it can obey.</summary>
	private void Turn(int step)
	{
		var all = _life.Companies;
		int at  = all.ToList().FindIndex(each => each.Number == _company.Number);
		_company = all[(at + step + all.Count) % all.Count];
		Chosen?.Invoke(MayMove ? _company : null);
	}

	private bool MayMove => _company is { Count: > 0, IsCursed: false, IsAway: false };

	private void Serve()
	{
		bool isNeeded = _life.AreTroopsNeeded(_company.IsAboard);
		if (!isNeeded) Refused?.Invoke();
		_company.IsChosen = isNeeded && !_company.IsChosen;
	}

	private void Refresh()
	{
		if (!Visible) return;
		if (!_company.Exists)
		{
			Close();
			return;
		}
		bool hasSoldiers = _company.Count > 0;
		GetNode<TextureRect>("%Emblem").Texture = MilitaryReport.EmblemOf(_company);
		Write("%Name", CompanyPanel.Text(_company.Name).Trim('"'));
		Write("%Soldiers", $"{_company.Count} {CompanyPanel.KindOf(_company)}");
		foreach (var (label, line) in new[] { ("%HealthLabel", CompanyPanel.HealthLabel), ("%MoraleLabel", CompanyPanel.MoraleLabel) })
			Write(label, CompanyPanel.Text(line));
		Write("%Health", CompanyPanel.HealthOf(_company), _company.Health < Low);
		Write("%Morale", CompanyPanel.MoraleOf(_company), _company.Morale < Low);
		Write("%Experience", CompanyPanel.ExperienceOf(_company));
		GetNode<Control>("%Experience").TooltipText = CompanyPanel.Text(CompanyPanel.ExperienceLabel);

		bool isAlone = _life.Companies.Count < 2;
		GetNode<BaseButton>("%Previous").Disabled = GetNode<BaseButton>("%Next").Disabled = isAlone;
		GetNode<CanvasItem>("%Facts").Visible  = hasSoldiers;
		GetNode<CanvasItem>("%Orders").Visible = hasSoldiers && !_company.IsAway;
		foreach (var (formation, _) in CompanyPanel.Orders)
			GetNode<Button>($"%Orders/{formation}").SetPressedNoSignal(formation == CompanyPanel.Simplify(_company.Formation));
		GetNode<CanvasItem>("%Move").Visible = MayMove;
		foreach (string path in new[] { "%Recall", "%Serve" }) GetNode<CanvasItem>(path).Visible = hasSoldiers && !_company.IsAway;
		GetNode<CanvasItem>("%Visit").Visible = !_company.IsAway;
		GetNode<Button>("%Recall").Icon = MilitaryReport.FortIcon(_company.IsHome);
		GetNode<Button>("%Serve").Icon  = MilitaryReport.ServiceIcon(_life.AreTroopsNeeded(_company.IsAboard), _company.IsChosen);

		string about = _company.IsAway ? MilitaryReport.Text(MilitaryReport.Abroad) : _company.IsCursed ? CompanyPanel.Text(CompanyPanel.Cursed)
			: !hasSoldiers ? CompanyPanel.Text(CompanyPanel.NobodyYet) : string.Empty;
		Write("%About", about);
		GetNode<CanvasItem>("%About").Visible = about.Length > 0;
	}

	private void Write(string path, string text, bool isBad = false)
	{
		var label = GetNode<Label>(path);
		label.Text = text;
		label.ThemeTypeVariation = isBad ? Bad : Usual;
	}
}
