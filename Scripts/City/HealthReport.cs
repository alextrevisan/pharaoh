using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

namespace pharaoh.Scripts.City;

/// <summary>How healthy the city is, who takes care of it and what the houses ask for.</summary>
public partial class HealthReport : ServicesReport
{
	private const int Village = 200, SmallSettlement = 16, FirstHealth = 17, HealthPerLine = 10;
	private const int FirstOutbreaks = 54;

	private static readonly int[] Names = [39, 40, 42];

	protected override int Texts => 56;

	public override void Show(SavedCity city, CityLife life)
	{
		var health = life.PublicHealth;
		Write("%Health", Text(city.Population < Village ? SmallSettlement : FirstHealth + city.Health / HealthPerLine));
		Write("%WorkingHeader", Text(3));
		Write("%PeopleHeader", Text(4));
		Write("%CoverageHeader", Text(5));
		for (int i = 0; i < Names.Length; i++) Fill(i, health.Services[i], Names[i], unit: 6, noCoverage: 2, firstCoverage: 43);
		int outbreaks = FirstOutbreaks + health.Outbreaks switch { 0 => 0, <= 2 => 1, <= 5 => 2, <= 8 => 3, _ => 4 };
		Write("%Malaria", $"{health.Apothecaries}  {Text(59)}\n{Text(outbreaks)} {Text(60)}");
		Write("%Foods", $"{health.Foods}  {Text(61)}");
		Write("%Advice", Text(health.Advice));
	}
}
