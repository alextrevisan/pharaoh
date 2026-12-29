using System.Globalization;
using System.Text;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Simulation;

/// <summary>
/// All that the game draws of a city, in words. Each field is written by itself, so that the name or the type of one may change and the
/// words stay the same.
/// </summary>
internal static class Drawing
{
    public static string Of(CityLife life, SavedCity city)
    {
        var text = new StringBuilder();
        void Write(FormattableString line) => text.Append(line.ToString(CultureInfo.InvariantCulture)).Append('\n');

        foreach (var figure in life.View.VisibleFigures())
        {
            Write($"figure {figure.Id} {figure.Archive} {figure.Image} {figure.X:R} {figure.Y:R} {figure.Layers} {figure.Height} {figure.Company}");
            if (figure.Cart is { } cart) Write($"cart {cart.Archive} {cart.Image} {cart.X} {cart.Y} {Bit(cart.IsBehind)} {Bit(cart.IsHarnessed)}");
            if (figure.Standard is { } standard) Write($"standard {standard.Pole} {standard.Badge} {standard.Flag} {standard.Emblem}");
            if (figure.Perch is { } perch) Write($"perch {perch.X} {perch.Y}");
            if (figure.Blocks is { } blocks) Write($"blocks {blocks.X} {blocks.Y}");
        }
        foreach (var (at, layers, ramp) in life.View.VisibleRamps())
            Write($"ramp {at.X} {at.Y} {layers} {ramp.Image.Archive} {ramp.Image.Index} {ramp.X} {ramp.Y} {ramp.Rows}");
        foreach (var (at, piles) in life.View.VisiblePiles())
            foreach (var pile in piles)
                Write($"pile {at.X} {at.Y} {pile.Archive} {pile.Image} {pile.X} {pile.Y} {Bit(pile.IsFromBottom)} {pile.MirroredIn}");
        foreach (var (at, image, hasWorkers, mirroredIn, onShore) in life.View.MovingImages())
        {
            Write($"moving {at.X} {at.Y} {image.Archive} {image.Index} {Bit(hasWorkers)} {mirroredIn}");
            if (onShore is { } work) Write($"shore {work.First} {work.Step} {work.Most} {work.X} {work.Y}");
        }
        foreach (var (at, image) in life.View.VisibleCrops()) Write($"crop {at.X} {at.Y} {image.Archive} {image.Index}");
        for (int y = 0; y < city.Map.Size; y++)
            for (int x = 0; x < city.Map.Size; x++)
            {
                // The file and the index, as many images share the number that the saved game has.
                if (life.View.ImageAt(x, y) is { } image) Write($"cell {x} {y} {image.Archive} {image.Index}");
                if (city.BuildingAt(x, y) != 0) Write($"under {x} {y} {CityView.LayersUnder(city, x, y)}");
            }
        return text.ToString();
    }

    private static int Bit(bool isSo) => isSo ? 1 : 0;
}
