using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The schools and the libraries, and what the houses ask for.</summary>
public partial class LearningReport : ServicesReport
{
	protected override TextSection Texts => new(57);

	public override void Show(SavedCity city, CityLife life)
	{
		var (services, advice) = life.Records.Learning;
		this.Write("%WorkingHeader", Texts[1]);
		this.Write("%PeopleHeader", Texts[2]);
		this.Write("%CoverageHeader", Texts[3]);
		Fill(0, services[0], name: 28, unit: 4, noCoverage: 7, firstCoverage: 8);
		Fill(1, services[1], name: 29, unit: 6, noCoverage: 7, firstCoverage: 8);
		this.Write("%Advice", Texts[advice]);
	}
}
