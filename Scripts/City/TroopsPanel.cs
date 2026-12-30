using System;
using System.Linq;
using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>
/// The company that waits for orders, in the control panel, over what is for the buildings, with the four orders that it may take. The original does not have it.
/// </summary>
public partial class TroopsPanel : Control
{
	private const int GoTip = 1, ReturnTip = 3, ServeTip = 5; // each goes on in the next line
	private const string Usual = "WhiteLabel", Bad = "YellowLabel";
	private const int Low = 50, ListGap = 16;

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
		GetNode<Label>("%Title").Text = GameText.Own("Military");
		for (int i = 0; i < GetNode("%Orders").GetChildCount(); i++)
		{
			int order = i;
			OnPressed(ButtonOf(order), () => _company.Form(_company.Orders[order]));
		}
		foreach (var (path, line) in new[] { ("%Visit", GoTip), ("%Serve", ServeTip) }) GetNode<Control>(path).TooltipText = TipOf(line);
		GetNode<BaseButton>("%List").Pressed += List;
		GetNode<PopupMenu>("%All").IdPressed += number => Show(_life.Records.Companies.First(each => each.Number == number), isVisited: true);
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
		var all = _life.Records.Companies;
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
		foreach (var company in _life.Records.Companies) list.AddItem(NameOf(company), company.Number);
		list.ResetSize();
		list.Position = (Vector2I)(GetScreenPosition() - new Vector2(list.Size.X + ListGap, 0));
		list.Popup();
	}

	private Button ButtonOf(int order) => GetNode("%Orders").GetChild<Button>(order);
	private static string NameOf(CompanyOrders company) => CompanyPanel.Texts[company.Name];
	private static string TipOf(int line) => $"{MilitaryReport.Texts[line]} {MilitaryReport.Texts[line + 1]}";

	private void Serve()
	{
		bool isNeeded = _life.Records.AreTroopsNeeded(_company.IsAboard);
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
		Write("%Name", NameOf(_company));
		Write("%Soldiers", $"{_company.Count} {CompanyPanel.KindOf(_company)}");
		foreach (var (label, line) in new[] { ("%HealthLabel", CompanyPanel.HealthLabel), ("%MoraleLabel", CompanyPanel.MoraleLabel) })
			Write(label, CompanyPanel.Texts[line]);
		Write("%Health", CompanyPanel.HealthOf(_company), _company.Health < Low);
		Write("%Morale", CompanyPanel.MoraleOf(_company), _company.Morale < Low);
		GetNode<Control>("%Soldiers").TooltipText = $"{CompanyPanel.Texts[CompanyPanel.ExperienceLabel]}: {CompanyPanel.ExperienceOf(_company)}";

		GetNode<CanvasItem>("%Previous").Visible = GetNode<CanvasItem>("%Next").Visible = _life.Records.Companies.Count > 1;
		GetNode<CanvasItem>("%Facts").Visible  = hasSoldiers;
		GetNode<CanvasItem>("%Orders").Visible = hasSoldiers && !_company.IsAway;
		for (int i = 0; i < _company.Orders.Count; i++) CompanyPanel.ShowOrder(ButtonOf(i), _company, i);
		foreach (string path in new[] { "%Recall", "%Serve" }) GetNode<CanvasItem>(path).Visible = hasSoldiers && !_company.IsAway;
		GetNode<CanvasItem>("%Visit").Visible = !_company.IsAway;
		var recall = GetNode<Button>("%Recall");
		recall.Icon        = MilitaryReport.FortIcon(_company.IsHome && !_company.CanGoBack);
		recall.TooltipText = _company.CanGoBack ? CompanyPanel.GoBackLabel : TipOf(ReturnTip);
		GetNode<Button>("%Serve").Icon  = MilitaryReport.ServiceIcon(_life.Records.AreTroopsNeeded(_company.IsAboard), _company.IsChosen);

		string about = _company.IsAway ? MilitaryReport.Texts[MilitaryReport.Abroad] : _company.IsCursed ? CompanyPanel.Texts[CompanyPanel.Cursed]
			: !hasSoldiers ? CompanyPanel.Texts[CompanyPanel.NobodyYet] : string.Empty;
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
