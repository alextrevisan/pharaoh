using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The workers of each sector, which ones are served first, and the wages.</summary>
public partial class WorkersReport : OverseerReport
{
	private static readonly TextSection Texts = new(50);
	private const int FirstSector = 1, Tips = 68, PriorityTip = 92, WagesTip = 93;

	[Export] public PackedScene Row { get; set; }
	[Export] public PackedScene Dialog { get; set; }

	private SavedCity _city;
	private CityLife _life;
	private Button[] _rows;

	public override void Show(SavedCity city, CityLife life)
	{
		(_city, _life) = (city, life);
		this.Write("%PriorityHeader", Texts[21]);
		this.Write("%SectorHeader", Texts[22]);
		this.Write("%NeedHeader", Texts[23]);
		this.Write("%HaveHeader", Texts[24]);
		this.Write("%WageHeader", Texts[14]);

		var list = GetNode("%Sectors");
		_rows = Enumerable.Range(0, SavedCity.Sectors).Select(sector =>
		{
			var row = Row.Instantiate<Button>();
			row.GetNode<Label>("Name").Text = Texts[FirstSector + sector];
			row.TooltipText = GameText.Get(Tips, PriorityTip, string.Empty);
			row.Pressed    += () => Choose((Sector)sector);
			list.AddChild(row);
			return row;
		}).ToArray();

		SetUp("%Lower", -1);
		SetUp("%Raise", 1);
		Refresh();

		void SetUp(string path, int change)
		{
			var button = GetNode<BaseButton>(path);
			button.TooltipText = GameText.Get(Tips, WagesTip, string.Empty);
			button.Pressed += () =>
			{
				_city.Wages += change;
				Refresh();
			};
		}
	}

	private void Choose(Sector sector)
	{
		var dialog = Dialog.Instantiate<PriorityDialog>();
		AddChild(dialog);
		dialog.Chosen += priority =>
		{
			_life.Commands.SetPriority(sector, priority);
			Refresh();
		};
		dialog.Open(_city, sector);
	}

	private void Refresh()
	{
		for (int i = 0; i < _rows.Length; i++)
		{
			var sector = (Sector)i;
			int priority = _city.PriorityOf(sector), needed = _city.NeededIn(sector), employed = _city.EmployedIn(sector);
			_rows[i].GetNode<CanvasItem>("Lock").Visible = priority > 0;
			_rows[i].GetNode<Label>("Priority").Text     = priority > 0 ? priority.ToString() : string.Empty;
			_rows[i].GetNode<Label>("Need").Text         = needed.ToString();
			_rows[i].GetNode<Label>("Have").Text         = employed.ToString();
			_rows[i].GetNode<Label>("Have").ThemeTypeVariation = employed == needed ? "WhiteLabel" : "YellowLabel";
		}
		this.Write("%Employed", $"{_city.Employed}  {Texts[12]}");
		this.Write("%Unemployed", $"{_city.Unemployed}  {Texts[13]} {_city.Unemployment}%)");
		this.Write("%Wages", $"{_city.Wages}  {Texts[15]} {Texts[18]}  {_life.Records.ExpectedWages} )");
		this.Write("%Payroll", $"{Texts[19]}  {Numbers.Of(_life.Records.ExpectedPayroll)} {GameText.Get(6, 0, "Db")}");
	}

}
