using Godot;
using Pharaoh.Core.Simulation;
using pharaoh.Scripts.Core;

namespace pharaoh.Scripts.City;

/// <summary>A report with a table of services: how many work, how many people they are enough for and what part of the city that is.</summary>
public abstract partial class ServicesReport : OverseerReport
{
	private const int PerWord = 10;

	/// <summary>The section of texts of the report.</summary>
	protected abstract int Texts { get; }

	/// <summary>The words for the coverage are one after the other in the texts, from the one for less than 10% to the one for all.</summary>
	protected void Fill(int row, ServiceStanding service, int name, int unit, int noCoverage, int firstCoverage)
	{
		var cells = GetNode("%Rows").GetChild(row);
		void Put(string cell, string text) => cells.GetNode<Label>(cell).Text = text;
		Put("Name", Text(name));
		Put("Working", service.Working.ToString());
		Put("People", $"{service.People}  {Text(unit)}");
		Put("Coverage", Text(service.Coverage <= 0 ? noCoverage : firstCoverage + service.Coverage / PerWord));
		if (cells.GetNodeOrNull<Label>("Shows") is { } shows) shows.Text = service.Shows.ToString();
	}

	protected void Write(string path, string text) => GetNode<Label>(path).Text = text;
	protected string Text(int line) => GameText.Get(Texts, line, string.Empty).Trim();
}
