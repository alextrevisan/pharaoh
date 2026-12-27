using System;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// The company that waits for orders, in the control panel, in place of the buttons of the buildings. The original does not have it.
/// </summary>
public partial class TroopsPanel : PanelContainer
{
	private const int GoTip = 1, ReturnTip = 3, ServeTip = 5; // each goes on in the next line
	private const string Usual = "WhiteLabel", Bad = "YellowLabel";
	private const int Low = 50, ListGap = 16;

	/// <summary>Each order looks as the mouse pointer that sends a company with it.</summary>
	private static OrderPointer PictureOf(Formation formation) => formation switch
	{
		Formation.Column   => OrderPointer.Column,
		Formation.LooseRow => OrderPointer.LooseRow,
		Formation.MopUp    => OrderPointer.MopUp,
		Formation.Charge   => OrderPointer.Sword,
		_                  => OrderPointer.March,
	};

	/// <summary>Now this company waits for orders.</summary>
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
			button.Icon        = GameCursor.Instance.PictureOf((int)PictureOf(formation));
			button.TooltipText = $"{CompanyPanel.Text(line)}\n{CompanyPanel.Text(line + 1)}";
			button.Visible     = true;
			OnPressed(button, () => _company.Form(formation));
			GetNode("%Orders").AddChild(button);
		}
		foreach (var (path, line) in new[] { ("%Visit", GoTip), ("%Serve", ServeTip) }) GetNode<Control>(path).TooltipText = TipOf(line);
		GetNode<Button>("%Name").Pressed += List;
		GetNode<PopupMenu>("%All").IdPressed += number => Show(_life.Companies.First(each => each.Number == number), isVisited: true);
		OnPressed(GetNode<BaseButton>("%Previous"), () => Turn(-1));
		OnPressed(GetNode<BaseButton>("%Next"), () => Turn(1));
		OnPressed(GetNode<BaseButton>("%Visit"), Visit);
		OnPressed(GetNode<BaseButton>("%Recall"), () =>
		{
			if (_company.CanGoBack) _company.GoBack();
			else _company.Recall();
		});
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
		Show(all[(at + step + all.Count) % all.Count]);
	}

	private void Show(CompanyOrders company, bool isVisited = false)
	{
		_company = company;
		if (isVisited) Visit();
		Chosen?.Invoke(company);
	}

	private void Visit() => Visited?.Invoke(new Vector2I(_company.Place.X, _company.Place.Y));

	/// <summary>All the companies, beside the panel. The one that the player picks comes up.</summary>
	private void List()
	{
		var list = GetNode<PopupMenu>("%All");
		list.Clear();
		foreach (var company in _life.Companies) list.AddItem(NameOf(company), company.Number);
		list.ResetSize();
		var name = GetNode<Control>("%Name");
		list.Position = (Vector2I)(name.GetScreenPosition() - new Vector2(list.Size.X + ListGap, 0));
		list.Popup();
	}

	private static string NameOf(CompanyOrders company) => CompanyPanel.Text(company.Name).Trim('"');
	private static string TipOf(int line) => $"{MilitaryReport.Text(line)} {MilitaryReport.Text(line + 1)}";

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
		GetNode<Button>("%Name").Text = NameOf(_company);
		Write("%Soldiers", $"{_company.Count} {CompanyPanel.KindOf(_company)}");
		foreach (var (label, line) in new[] { ("%HealthLabel", CompanyPanel.HealthLabel), ("%MoraleLabel", CompanyPanel.MoraleLabel) })
			Write(label, CompanyPanel.Text(line));
		Write("%Health", CompanyPanel.HealthOf(_company), _company.Health < Low);
		Write("%Morale", CompanyPanel.MoraleOf(_company), _company.Morale < Low);
		GetNode<Control>("%Soldiers").TooltipText = $"{CompanyPanel.Text(CompanyPanel.ExperienceLabel)}: {CompanyPanel.ExperienceOf(_company)}";

		bool isAlone = _life.Companies.Count < 2;
		GetNode<BaseButton>("%Previous").Disabled = GetNode<BaseButton>("%Next").Disabled = isAlone;
		GetNode<CanvasItem>("%Facts").Visible  = hasSoldiers;
		GetNode<CanvasItem>("%Orders").Visible = hasSoldiers && !_company.IsAway;
		foreach (var (formation, _) in CompanyPanel.Orders)
			GetNode<Button>($"%Orders/{formation}").SetPressedNoSignal(formation == CompanyPanel.Simplify(_company.Formation));
		foreach (string path in new[] { "%Recall", "%Serve" }) GetNode<CanvasItem>(path).Visible = hasSoldiers && !_company.IsAway;
		GetNode<CanvasItem>("%Visit").Visible = !_company.IsAway;
		var recall = GetNode<Button>("%Recall");
		recall.Icon        = MilitaryReport.FortIcon(_company.IsHome && !_company.CanGoBack);
		recall.TooltipText = _company.CanGoBack ? "Return to the last position" : TipOf(ReturnTip);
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
