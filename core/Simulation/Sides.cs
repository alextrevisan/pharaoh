using System;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// How those who go around the city look when the player turns the view. In the city each one keeps the image for the side
    /// that it faces when the north is up.
    /// </summary>
    internal static class Sides
    {
        private const int Count = 8, OfMissile = 32;

        public static int ImageOf(Figure figure, int turn)
        {
            if (turn == 0) return figure.Image;
            if (figure.Type is Fighters.Arrow or Fighters.Spear or Hunting.Spear)
            {
                int first = Fighters.MissileOf(figure.Type), way = figure.Image - first;
                return way is >= 0 and < OfMissile ? first + (way + OfMissile - turn * OfMissile / Turning.Turns) % OfMissile : figure.Image;
            }
            return SideOf(figure) is { } side ? figure.Image - side + Turning.Direction(side, turn) : figure.Image;
        }

        /// <summary>The side that its image shows, or null if it looks the same from all of them.</summary>
        private static int? SideOf(Figure figure)
        {
            if (figure.Type is Hunting.Birds or Shoals.Shoal or Shoals.Mark or Army.Standard) return null;
            if (Hunting.IsAnimal(figure.Type)) return figure.Action == Hunting.Dying ? null : figure.Facing % Count;
            if (figure.Type == Hunting.Hunter && figure.Action == Hunting.Shooting) return figure.FightSide % Count;
            if (figure.Type == Fishing.Boat && figure.Action == Fishing.AtWork) return (figure.Facing + Fishing.TurnedAtWork) % Count;
            if (figure.Action == Combat.Dying) return Beasts.LiesOnItsSide(figure) ? figure.Facing % Count : null; // the boats sink too
            return Combat.IsFighting(figure) && (Beasts.Has(figure.Type) || Fighters.FightOf(figure.Type, 0) != null) ? figure.FightSide : figure.Facing % Count;
        }

        public static bool IsChariot(Figure figure) => figure.Type is Army.Charioteer or Fighters.EgyptianCharioteer or Fighters.ForeignCharioteer;

        /// <summary>What someone pushes or pulls, or the chariot that takes him.</summary>
        public static (int Image, int X, int Y) CartOf(Figure figure, int turn)
        {
            var (image, at) = (figure.CartImage, figure.CartOffset);
            if (turn == 0) return (image, at.X, at.Y);
            bool isChariot = IsChariot(figure);
            var places     = isChariot ? Army.ChariotOffsets : Carts.Offsets;
            int place      = Array.IndexOf(places, at);
            if (place < 0) return (image, at.X, at.Y);
            int side = !isChariot && Carts.IsOnSledge(figure.Resource) ? (place + Count / 2) % Count : place;
            var turned = places[Turning.Direction(place, turn)];
            return (image - side + Turning.Direction(side, turn), turned.X, turned.Y);
        }
    }
}
