using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

namespace pharaoh.Scripts.City;

/// <summary>The stages, the shows on them and what the houses ask for.</summary>
public partial class DiversionsReport : ServicesReport
{
	private static readonly int[] Names = [47, 48, 49, 50, 56];

	protected override int Texts => 58;

	public override void Show(SavedCity city, CityLife life)
	{
		var (services, advice) = life.Diversions;
		Write("%WorkingHeader", $"{Text(1)}\n{Text(55)}");
		Write("%ShowsHeader", Text(2));
		Write("%PeopleHeader", Text(3));
		Write("%CoverageHeader", Text(4));
		for (int i = 0; i < Names.Length; i++) Fill(i, services[i], Names[i], unit: 5, noCoverage: 35, firstCoverage: 36);
		Write("%Advice", Text(advice));
	}
}
