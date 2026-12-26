using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

namespace pharaoh.Scripts.City;

/// <summary>The schools and the libraries, and what the houses ask for.</summary>
public partial class LearningReport : ServicesReport
{
	protected override int Texts => 57;

	public override void Show(SavedCity city, CityLife life)
	{
		var (services, advice) = life.Learning;
		Write("%WorkingHeader", Text(1));
		Write("%PeopleHeader", Text(2));
		Write("%CoverageHeader", Text(3));
		Fill(0, services[0], name: 28, unit: 4, noCoverage: 7, firstCoverage: 8);
		Fill(1, services[1], name: 29, unit: 6, noCoverage: 7, firstCoverage: 8);
		Write("%Advice", Text(advice));
	}
}
