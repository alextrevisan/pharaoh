using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;
using pharaoh.Scripts.View;

namespace pharaoh.Scripts.City;

/// <summary>What an overseer shows about the city.</summary>
public abstract partial class OverseerReport : Control
{
	/// <summary>Of the panel behind the report. The hall of the palace is seen under those that need less.</summary>
	[Export] public int Height { get; set; } = 432;

	public abstract void Show(SavedCity city, CityLife life);

	/// <summary>In some languages the title takes the place of what is beside it.</summary>
	public virtual void MakeRoomFor(float titleEnd) { }
}

/// <summary>The reports of the overseers, with a tab for each one. Time stops until it closes.</summary>
public partial class Overseers : Control
{
	/// <summary>Places of the overseers in the menu and in the tabs.</summary>
	public const int Workers = 0, Military = 1, Political = 2, Ratings = 3, Commerce = 4, Population = 5, Health = 6, Learning = 7, Diversions = 8, Temples = 9, Treasury = 10, Chief = 11, Monuments = 12;

	private const int Count = 13, FirstIcon = 402, FirstTip = 71, LeaveTip = 84;
	private const int Menu = 4, Tips = 68, Politics = 52; // text sections
	private const int PoliticalFor = 81;
	private const int HelpFromBottom = 39;

	/// <summary>Another tab was chosen.</summary>
	public event Action<int> Changed;
	/// <summary>The player wants to see the map of the kingdom.</summary>
	public event Action MapAsked;
	/// <summary>The player wants to see a cell of the city.</summary>
	public event Action<Vector2I> Visited;
	/// <summary>The city paid for something.</summary>
	public event Action Paid;

	/// <summary>The report of each overseer.</summary>
	[Export] public PackedScene[] Reports { get; set; } = [];

	private SavedCity _city;
	private CityLife _life;
	private TextureButton[] _tabs;
	private int _overseer;

	/// <summary>The player wants to know more about this overseer.</summary>
	public event Action<int> HelpAsked;

	/// <summary>The missions that ask for no rating do not have its overseer, and trade may come with a lesson.</summary>
	public static bool IsIn(int overseer, SavedCity city) => overseer == Commerce ? city.Permissions.CanTrade : overseer != Ratings
		|| city.Scenario is { Culture: not null } or { Prosperity: not null } or { Monument: not null } or { Kingdom: not null };

	public void Open(int overseer, SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		_tabs = GetNode("%Tabs").GetChildren().Cast<TextureButton>().Take(Count).ToArray();
		for (int i = 0; i < Count; i++)
		{
			int each = i;
			_tabs[i].Disabled    = !IsIn(i, city);
			_tabs[i].TooltipText = GameText.Get(Tips, FirstTip + i, string.Empty);
			_tabs[i].Pressed    += () => Turn(each);
		}
		GetNode<BaseButton>("%Help").Pressed += () => HelpAsked?.Invoke(_overseer);
		var leave = GetNode<BaseButton>("%Leave");
		leave.TooltipText = GameText.Get(Tips, LeaveTip, "Return to main city view");
		leave.Pressed    += QueueFree;
		Turn(overseer);
	}

	private void Turn(int overseer)
	{
		_overseer = overseer;
		_tabs[overseer].SetPressedNoSignal(true);
		GetNode<TextureRect>("%Icon").Texture = GD.Load<Texture2D>($"vfs://Pharaoh_General.sg3/{FirstIcon + overseer}.png");
		GetNode<Label>("%Title").Text = overseer == Political ? $"{GameText.Get(Politics, PoliticalFor, string.Empty).Trim()} {FamilyHome.FamilyName}"
			: GameText.Get(Menu, overseer + 1, string.Empty);
		var place = GetNode("%Report");
		foreach (var old in place.GetChildren()) old.QueueFree();
		var report = Reports[overseer].Instantiate<OverseerReport>();
		place.AddChild(report);
		var panel = GetNode<Control>("Screen/Panel");
		var help  = GetNode<Control>("%Help");
		panel.Size    = new Vector2(panel.Size.X, report.Height);
		help.Position = new Vector2(help.Position.X, report.Height - HelpFromBottom);
		var title = GetNode<Label>("%Title");
		report.MakeRoomFor(title.Position.X + title.GetThemeFont("font").GetStringSize(title.Text).X);
		if (report is CommerceReport commerce) commerce.MapAsked += () => MapAsked?.Invoke();
		if (report is TemplesReport temples) temples.Paid += () => Paid?.Invoke();
		if (report is PoliticalReport political) political.Paid += () => Paid?.Invoke();
		if (report is MonumentsReport monuments) monuments.Visited += cell => Visited?.Invoke(cell);
		if (report is MilitaryReport military)
		{
			military.Visited += cell => Visited?.Invoke(cell);
			military.Titled  += title => GetNode<Label>("%Title").Text = title;
		}
		if (report is PopulationReport population) population.Titled += title => GetNode<Label>("%Title").Text = title;
		if (report is ChiefReport chief)
		{
			chief.OverseerAsked += Turn;
			chief.HelpAsked     += () => HelpAsked?.Invoke(Chief);
		}
		report.Show(_city, _life);
		Changed?.Invoke(overseer);
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }) return;
		GetViewport().SetInputAsHandled();
		QueueFree();
	}
}
