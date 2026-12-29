using System;
using System.Linq;
using Godot;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>The money of the city, this year and the last one, and the tax rate.</summary>
public partial class TreasuryReport : OverseerReport
{
	private static readonly TextSection Texts = new(60);
	private const int Money = 8, TaxTip = 122;

	public override void Show(SavedCity city, CityLife life)
	{
		var accounts = city.Accounts;
		this.Write("%TaxRate", Texts[1]);
		this.Write("%LastYear", Texts[6]);
		this.Write("%ThisYear", Texts[7]);
		WriteBlock("Incomes", [(Texts[8], Entry.Taxes), (Texts[9], Entry.Exports), (Texts[20], Entry.Donations), (Texts[24], Entry.Gold)]);
		WriteLine("Income", Texts[10], accounts.IncomeLastYear, accounts.Income);
		WriteBlock("Expenses",
		[
			(Texts[11], Entry.Imports), (Texts[12], Entry.Wages), (Texts[13], Entry.Construction),
			($"{Texts[14]}  {city.Scenario.InterestRate}%", Entry.Interest), (Texts[15], Entry.Salary), (Texts[16], Entry.Theft),
			(Texts[21], null), (Texts[22], Entry.Requests),
		], tribute: 6);
		WriteLine("Spent", Texts[17], accounts.SpentLastYear, accounts.Spent);
		WriteLine("Net", Texts[18], accounts.IncomeLastYear - accounts.SpentLastYear, accounts.Income - accounts.Spent);
		WriteLine("Balance", Texts[19], accounts.BalanceLastYear, city.Funds);

		SetUp("%Lower", -1);
		SetUp("%Raise", 1);
		ShowTaxes();

		void SetUp(string path, int change)
		{
			var button = GetNode<BaseButton>(path);
			button.TooltipText = GameText.Get(68, TaxTip, "Adjust city tax rate");
			button.Pressed += () =>
			{
				accounts.TaxRate += change;
				ShowTaxes();
			};
		}

		void ShowTaxes()
		{
			this.Write("%Assets", $"{Texts[city.Funds < 0 ? 3 : 2]}   {Deben(Math.Abs(city.Funds))}");
			this.Write("%Expected", $"{accounts.TaxRate}%  {Texts[4]}   {Deben(life.Records.ExpectedTaxes)}");
			this.Write("%Registered", $"{accounts.Registered}%  {Texts[5]}     {Numbers.Of(accounts.Uncollected)}{GameText.Get(6, 0, "Db").ToLower()} {Texts[23]}");
		}

		void WriteBlock(string block, (string Name, Entry? Entry)[] lines, int tribute = -1)
		{
			this.Write($"%Names{block}", string.Join("\n", lines.Select(line => line.Name)));
			this.Write($"%Last{block}", string.Join("\n", lines.Select((line, i) => Numbers.Of(i == tribute ? accounts.TributeLastYear : line.Entry is { } entry ? accounts.LastYear(entry) : 0))));
			this.Write($"%This{block}", string.Join("\n", lines.Select(line => Numbers.Of(line.Entry is { } entry ? accounts.ThisYear(entry) : 0))));
		}
	}

	private void WriteLine(string line, string name, int lastYear, int thisYear)
	{
		this.Write($"%Names{line}", name);
		this.Write($"%Last{line}", Numbers.Of(lastYear));
		this.Write($"%This{line}", Numbers.Of(thisYear));
	}



	private static string Deben(int amount) => $"{Numbers.Of(amount)} {GameText.Get(Money, 1, "Deben")}";
}
