using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The fish that jump out of the water where there are plenty, and go on after a while.</summary>
    internal class Shoals(CityScene scene)
    {
        public const int Shoal = FigureType.Shoal;
        /// <summary>It marks the place of a shoal, and is never seen.</summary>
        public const int Mark = FigureType.ShoalMark;

        private const int FirstImage = 15996, LastFrame = 24;
        private const int ShortestWait = 25, WaitRange = 100;

        /// <summary>The files of the missions have other image numbers.</summary>
        public void Show()
        {
            foreach (var figure in scene.City.Figures())
                if (figure.Type == Mark) figure.IsHidden = true;
                else if (figure.Type == Shoal) Draw(figure);
        }

        public void Move(Figure shoal)
        {
            if (shoal.Frame < LastFrame)
            {
                shoal.Frame++;
                shoal.ExtraWait = (byte)scene.Random.Next(WaitRange);
            }
            else if (++shoal.Wait >= shoal.ExtraWait + ShortestWait)
            {
                (shoal.Wait, shoal.Frame) = (0, 0);
            }
            Draw(shoal);
        }

        private static void Draw(Figure shoal) => shoal.Image = FirstImage + Math.Min((int)shoal.Frame, LastFrame);
    }
}
