using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The stages, the shows on them and what the houses ask for.</summary>
public partial class DiversionsReport : ServicesReport
{
	private static readonly int[] Names = [47, 48, 49, 50, 56];

	protected override TextSection Texts => new(58);

	public override void Show(SavedCity city, CityLife life)
	{
		var (services, advice) = life.Records.Diversions;
		this.Write("%WorkingHeader", $"{Texts[1]}\n{Texts[55]}");
		this.Write("%ShowsHeader", Texts[2]);
		this.Write("%PeopleHeader", Texts[3]);
		this.Write("%CoverageHeader", Texts[4]);
		for (int i = 0; i < Names.Length; i++) Fill(i, services[i], Names[i], unit: 5, noCoverage: 35, firstCoverage: 36);
		this.Write("%Advice", Texts[advice]);
	}
}
