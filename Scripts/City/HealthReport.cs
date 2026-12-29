using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>How healthy the city is, who takes care of it and what the houses ask for.</summary>
public partial class HealthReport : ServicesReport
{
	private const int Village = 200, SmallSettlement = 16, FirstHealth = 17, HealthPerLine = 10;
	private const int FirstOutbreaks = 54;

	private static readonly int[] Names = [39, 40, 42];

	protected override TextSection Texts => new(56);

	public override void Show(SavedCity city, CityLife life)
	{
		var health = life.Records.PublicHealth;
		this.Write("%Health", Texts[city.Population < Village ? SmallSettlement : FirstHealth + city.Health / HealthPerLine]);
		this.Write("%WorkingHeader", Texts[3]);
		this.Write("%PeopleHeader", Texts[4]);
		this.Write("%CoverageHeader", Texts[5]);
		for (int i = 0; i < Names.Length; i++) Fill(i, health.Services[i], Names[i], unit: 6, noCoverage: 2, firstCoverage: 43);
		int outbreaks = FirstOutbreaks + health.Outbreaks switch { 0 => 0, <= 2 => 1, <= 5 => 2, <= 8 => 3, _ => 4 };
		this.Write("%Malaria", $"{health.Apothecaries}  {Texts[59]}\n{Texts[outbreaks]} {Texts[60]}");
		this.Write("%Foods", $"{health.Foods}  {Texts[61]}");
		this.Write("%Advice", Texts[health.Advice]);
	}
}
