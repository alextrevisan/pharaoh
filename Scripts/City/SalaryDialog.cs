using Godot;
using Pharaoh.Core.GameData;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>Chooses the rank whose salary the player gets.</summary>
public partial class SalaryDialog : FamilyDialog
{
	private const int FirstRank = 4;

	protected override void Show(Family family)
	{
		this.Write("%Title", Texts[15]);
		this.Write("%Notice", Texts[!family.MayHaveSalary ? 77 : family.SalaryRank > family.Rank ? 71 : 76]);
		var rows = GetNode("%Ranks").GetChildren();
		for (int i = 0; i < rows.Count; i++)
		{
			int rank = i;
			var row  = (Button)rows[i];
			row.GetNode<Label>("Text").Text = $"{Texts[FirstRank + i]}  {Deben(Family.SalaryOf(i))}";
			row.TooltipText = Tip(99);
			row.Disabled = !family.MayHaveSalary;
			row.Pressed += () =>
			{
				family.ChooseSalary(rank);
				Finish();
			};
		}
	}
}
