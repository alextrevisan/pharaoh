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
	private const int Texts = 60, Money = 8, TaxTip = 122;

	public override void Show(SavedCity city, CityLife life)
	{
		var accounts = city.Accounts;
		Write("%TaxRate", Text(1));
		Write("%LastYear", Text(6));
		Write("%ThisYear", Text(7));
		WriteBlock("Incomes", [(Text(8), Entry.Taxes), (Text(9), Entry.Exports), (Text(20), Entry.Donations), (Text(24), Entry.Gold)]);
		WriteLine("Income", Text(10), accounts.IncomeLastYear, accounts.Income);
		WriteBlock("Expenses",
		[
			(Text(11), Entry.Imports), (Text(12), Entry.Wages), (Text(13), Entry.Construction),
			($"{Text(14)}  {city.Scenario.InterestRate}%", Entry.Interest), (Text(15), Entry.Salary), (Text(16), Entry.Theft),
			(Text(21), null), (Text(22), Entry.Requests),
		], tribute: 6);
		WriteLine("Spent", Text(17), accounts.SpentLastYear, accounts.Spent);
		WriteLine("Net", Text(18), accounts.IncomeLastYear - accounts.SpentLastYear, accounts.Income - accounts.Spent);
		WriteLine("Balance", Text(19), accounts.BalanceLastYear, city.Funds);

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
			Write("%Assets", $"{Text(city.Funds < 0 ? 3 : 2)}   {Deben(Math.Abs(city.Funds))}");
			Write("%Expected", $"{accounts.TaxRate}%  {Text(4)}   {Deben(life.ExpectedTaxes)}");
			Write("%Registered", $"{accounts.Registered}%  {Text(5)}     {Numbers.Of(accounts.Uncollected)}{GameText.Get(6, 0, "Db").ToLower()} {Text(23)}");
		}

		void WriteBlock(string block, (string Name, Entry? Entry)[] lines, int tribute = -1)
		{
			Write($"%Names{block}", string.Join("\n", lines.Select(line => line.Name)));
			Write($"%Last{block}", string.Join("\n", lines.Select((line, i) => Numbers.Of(i == tribute ? accounts.TributeLastYear : line.Entry is { } entry ? accounts.LastYear(entry) : 0))));
			Write($"%This{block}", string.Join("\n", lines.Select(line => Numbers.Of(line.Entry is { } entry ? accounts.ThisYear(entry) : 0))));
		}
	}

	private void WriteLine(string line, string name, int lastYear, int thisYear)
	{
		Write($"%Names{line}", name);
		Write($"%Last{line}", Numbers.Of(lastYear));
		Write($"%This{line}", Numbers.Of(thisYear));
	}

	private void Write(string path, string text) => GetNode<Label>(path).Text = text;

	private static string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();

	private static string Deben(int amount) => $"{Numbers.Of(amount)} {GameText.Get(Money, 1, "Deben")}";
}
