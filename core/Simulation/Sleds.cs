using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What peasants bring from the storage yards for the monuments, on a sled that six of them pull.</summary>
    internal class Sleds(CityScene scene, Walking walking, Storage storage)
    {
        public const int Units = 400;
        internal const int PullingImage = 7037;
        private const int OtherPullingImage = 7133, SledImage = 9087, Pullers = 5;

        private readonly SavedCity _city = scene.City;

        /// <summary>The closest storage yard that can fill a sled.</summary>
        public Building? YardFor((int X, int Y) entry, int material)
        {
            if (_city.Commerce.IsStockpiled(material)) return null;
            var yards = _city.Buildings().Where(b => b is { Type: BuildingCatalog.StorageYard, HasRoad: true } && storage.Lets(b, StoreUsers.Monuments) && storage.StockOf(b, material) >= Units).ToArray();
            return yards.Length == 0 ? null : yards.MinBy(yard => Math.Abs(yard.X - entry.X) + Math.Abs(yard.Y - entry.Y));
        }

        /// <summary>Five more peasants show up at the yard to pull the sled. False if the material is gone.</summary>
        public bool Load(Figure leader, (int X, int Y) entry, int material)
        {
            var yard = _city.Building(leader.Target);
            if (yard is not { InUse: true, Type: BuildingCatalog.StorageYard } || !storage.Lets(yard, StoreUsers.Monuments) || storage.StockOf(yard, material) < Units) return false;
            if (!walking.Head(leader, entry)) return false;
            leader.Amount = storage.Take(yard, material, Units);
            leader.Action = Monuments.Hauling;
            int ahead = leader.Id;
            for (int i = 0; i <= Pullers && walking.Appear(i < Pullers ? Monuments.Puller : Monuments.Sled, leader.At, Monuments.Pulling) is { } figure; i++)
            {
                figure.Follows  = ahead;
                figure.Resource = i < Pullers ? (byte)0 : (byte)material;
                ahead = figure.Id;
                Pull(figure);
            }
            return true;
        }

        private static void Pull(Figure figure)
        {
            if (figure.Type == Monuments.Sled) figure.Image = SledImage + figure.Direction;
            else Walking.Animate(figure, figure.Id % 2 == 0 ? PullingImage : OtherPullingImage);
        }

        /// <summary>Those who pull go where the one ahead just was, and the sled behind them.</summary>
        public void Follow(Figure figure)
        {
            var ahead = _city.Figure(figure.Follows);
            if (!ahead.InUse || ahead.Type is not (Farming.Peasant or Monuments.Puller)) _city.FigureStore.Delete(figure);
            else if (walking.Trail(figure, ahead.Previous)) Pull(figure);
        }

        /// <summary>Someone comes out of a building to work on another one, or to fetch something for it. Null if there is no way.</summary>
        public Figure? Send(int type, Building from, (int X, int Y) to, int target, FigureAction action, int image)
        {
            if (walking.Appear(type, from.Road, action) is not { } figure) return null;
            (figure.Building, figure.Target, figure.Image) = (from.Id, target, image);
            if (walking.Head(figure, to)) return figure;
            _city.FigureStore.Delete(figure);
            return null;
        }

        public static void GoAcross(Figure figure, (int X, int Y) to, FigureAction action)
        {
            figure.Action = action;
            Walking.Aim(figure, to);
        }

        public void GoHome(Figure figure, FigureAction action)
        {
            var home = _city.Building(figure.Building);
            figure.Action = action;
            if (!home.InUse || !home.HasRoad || !walking.Head(figure, home.Road)) _city.FigureStore.Delete(figure);
        }
    }
}
