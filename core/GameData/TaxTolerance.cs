using System;
using System.Globalization;
using System.Linq;

namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What people think of the taxes, from the Tax_Sentiment_Model_*.txt tables. There is a line for each tax rate and
    /// in it a number for each tenth of the people who pay, after the one for nobody.
    /// </summary>
    public sealed class TaxTolerance
    {
        /// <summary>For when there is no table: nobody cares.</summary>
        public static readonly TaxTolerance None = new([]);

        private readonly int[][] _rates;

        private TaxTolerance(int[][] rates) => _rates = rates;

        /// <summary>Table of a difficulty level, from easiest (0) to hardest (4).</summary>
        public static string FileFor(int difficulty) => $"Tax_Sentiment_{BuildingModels.FileFor(difficulty)["Pharaoh_".Length..]}";

        public static TaxTolerance Parse(string content) => new(content.ReplaceLineEndings("\n").Split('\n')
            .Where(line => !line.StartsWith(';') && line.Contains('{'))
            .Select(line => line[(line.IndexOf('{') + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries).TakeWhile(value => !value.Contains('}'))
                .Select(value => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : 0).ToArray())
            .ToArray());

        /// <summary>How much the mood changes with this tax rate if this percentage of the people pays it.</summary>
        public int For(int rate, int payers)
        {
            if (rate < 0 || rate >= _rates.Length || _rates[rate].Length == 0) return 0;
            return _rates[rate][Math.Min(_rates[rate].Length - 1, payers == 0 ? 0 : payers / 10 + 1)];
        }
    }
}
