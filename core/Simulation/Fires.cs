using System;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>
    /// Buildings that catch fire or fall down when nobody looks after them, the ruins that burn and spread the fire, and
    /// the marshals who put it out.
    /// </summary>
    internal class Fires(CityScene scene, Walking walking)
    {
        public const int Marshal = FigureType.Marshal;

        private const FigureAction GoingToFire = (FigureAction)12, AtFire = (FigureAction)13;

        /// <summary>What the ground still is under a ruin or its rubble.</summary>
        private const Terrain Ground = Terrain.Groundwater | Terrain.Meadow | Terrain.Floodplain | Terrain.Marsh | Terrain.Watered | Terrain.Dune;

        private const int MostRisk = 1000;
        private const int Groups = 8, HighestFactor = 5, DesertRisk = 3; // each day the risk of fire grows in one group
        private const int LongestStart = 8, BurningDays = 32, DaysBetweenSparks = 8, DaysInDesert = 4, SparkShare = 4;
        private const int Desert = 2; // climate
        private const int MarshalSight = 25, FightReach = 2, FightTime = 50;
        private const int WalkImage = 955, FightImage = 1059, FightFrames = 22;

        private readonly SavedCity _city = scene.City;
        private int _wind; // where the fires of all the city spread to. It is not in the saved games

        /// <summary>The fires spread to another side each year.</summary>
        public void TurnYear() => _wind = scene.Random.Next(Paths.Directions.Length);

        private bool IsInDesert => scene.Map.Climate == Desert;

        /// <summary>Gives the type of the building. A fire that spreads is not another fire.</summary>
        public event Action<int, (int X, int Y)>? Ignited, Collapsed;

        /// <summary>One more day without a visit for every building.</summary>
        public void Update()
        {
            int today = scene.Random.Next(Groups);
            foreach (var each in _city.Buildings().Where(b => b.Type != BuildingCatalog.BurningRuin).ToArray())
            {
                var building = each;
                if (!building.InUse || building.Previous != 0) continue; // the first part answers for all
                var model = scene.Models[building.Type];
                building.DamageRisk = scene.IsOnFloodplain(building) ? 0 : building.DamageRisk + model.DamageRisk;
                if (building.DamageRisk >= MostRisk)
                {
                    Collapse(building);
                    continue;
                }
                if (building is { IsHouse: true, Population: 0 }) building.FireRisk = 0;
                else if (model.FireRisk > 0 && ((building.Id + scene.Map.RandomAt(building.X, building.Y)) & (Groups - 1)) == today)
                    building.FireRisk += model.FireRisk * scene.Random.Next(1, HighestFactor + 1) + (building.IsHouse || !IsInDesert ? 0 : DesertRisk);
                if (building.FireRisk < MostRisk) continue;
                var (type, place) = (building.Type, (building.X, building.Y));
                Ignite(building);
                Ignited?.Invoke(type, place);
            }
        }

        /// <summary>The cells that will be in ruins, which keep the name of the building.</summary>
        private (int X, int Y)[] CellsOf(Building building)
        {
            var cells = scene.GroundOf(building);
            foreach (var (x, y) in cells) _city.Land.SetRuin(x, y, building.Type);
            return cells;
        }

        /// <summary>Leaves only rubble of the building.</summary>
        public void Raze(Building building)
        {
            var cells = CellsOf(building);
            scene.Remove(building);
            foreach (var at in cells) LeaveRubble(at);
            scene.JoinWalls(cells);
        }

        private void Collapse(Building building)
        {
            var (type, place) = (building.Type, (building.X, building.Y));
            Raze(building);
            Collapsed?.Invoke(type, place);
        }

        /// <summary>Each cell of the building becomes a ruin that burns by itself.</summary>
        public void Ignite(Building building)
        {
            var cells = CellsOf(building);
            scene.Remove(building);
            foreach (var at in cells)
            {
                if (IsOnWater(at) || _city.BuildingStore.New() is not { } ruin)
                {
                    LeaveRubble(at);
                    continue;
                }
                ruin.Create(BuildingCatalog.BurningRuin, at.X, at.Y, 1, scene.Map);
                ruin.Sector      = Sector.None;
                ruin.IsFireproof = true;
                ruin.DaysBurning = (byte)scene.Random.Next(1, LongestStart + 1);
                _city.BuildingStore.SetAt(at.X, at.Y, ruin.Id);
                scene.SetCell(at, new CityCell(scene.Map.NumberOf(Ruins.Burning(scene.Map.RandomAt(at.X, at.Y))), CityMap.SingleCell, GroundAt(at) | Terrain.Building));
            }
        }

        private Terrain GroundAt((int X, int Y) at) => scene.Map.TerrainAt(at.X, at.Y) & Ground;

        /// <summary>The part of a dock that is not on land. A flooded farm is.</summary>
        private bool IsOnWater((int X, int Y) at) => (scene.Map.TerrainAt(at.X, at.Y) & (Terrain.Water | Terrain.Floodplain)) == Terrain.Water;

        /// <summary>What was in the cell falls, and is not a building.</summary>
        public void Ruin((int X, int Y) at)
        {
            LeaveRubble(at);
            scene.JoinWalls([at]);
        }

        private void LeaveRubble((int X, int Y) at) =>
            scene.SetCell(at, IsOnWater(at) ? Shore.WaterAt(scene.Map, at) : new CityCell(scene.Map.NumberOf(Ruins.Rubble(scene.Map.RandomAt(at.X, at.Y))), CityMap.SingleCell, GroundAt(at) | Terrain.Rubble));

        /// <summary>The ruins burn out little by little, and now and then the fire reaches a neighbor.</summary>
        public void Burn()
        {
            foreach (var each in _city.Buildings().Where(b => b.Type == BuildingCatalog.BurningRuin).ToArray())
            {
                var ruin = each;
                if (++ruin.DaysBurning > BurningDays)
                {
                    var at = (ruin.X, ruin.Y);
                    scene.Remove(ruin);
                    LeaveRubble(at);
                }
                else if (ruin.DaysBurning % (IsInDesert ? DaysInDesert : DaysBetweenSparks) == 0 && scene.Random.Next(SparkShare) == 0) Spread(ruin);
            }
        }

        private void Spread(Building ruin)
        {
            foreach (int turn in new[] { 0, -1, 1 })
            {
                var way = Paths.Directions[(_wind + turn + Paths.Directions.Length) % Paths.Directions.Length];
                var (x, y) = (ruin.X + way.X, ruin.Y + way.Y);
                if (!scene.Map.Contains(x, y) || _city.BuildingAt(x, y) is not (not 0 and var id)) continue;
                var building = _city.Building(id);
                if (!building.InUse || building.IsFireproof || BuildingCatalog.Fireproof.Contains(building.Type)) continue; // those without risk burn too
                while (building.Type == BuildingCatalog.StorageSpace && building.Previous != 0) building = _city.Building(building.Previous);
                Ignite(building);
                return;
            }
        }

        /// <summary>Takes over a marshal while there is a fire near. False if it should go on with its round.</summary>
        public bool Fight(Figure marshal)
        {
            switch (marshal.Action)
            {
                case GoingToFire:
                    if (!IsBurning(marshal.Target)) return Leave(marshal);
                    if (walking.Walk(marshal)) Walking.Animate(marshal, WalkImage);
                    else if (Distance(marshal, _city.Building(marshal.Target)) > FightReach) return Leave(marshal);
                    else
                    {
                        var ruin = _city.Building(marshal.Target);
                        var side = (Math.Sign(ruin.X - marshal.At.X), Math.Sign(ruin.Y - marshal.At.Y));
                        if (Array.IndexOf(Paths.Directions, side) is >= 0 and var direction) marshal.Direction = (byte)direction;
                        marshal.Action = AtFire;
                        marshal.Wait   = FightTime;
                        marshal.Frame  = 0;
                    }
                    return true;
                case AtFire:
                    marshal.Frame = (byte)((marshal.Frame + 1) % FightFrames);
                    marshal.Image = FightImage + marshal.Direction % Paths.Directions.Length + Paths.Directions.Length * marshal.Frame;
                    if (--marshal.Wait > 0) return true;
                    if (IsBurning(marshal.Target))
                    {
                        var ruin = _city.Building(marshal.Target);
                        ruin.DaysBurning = BurningDays;
                    }
                    return Leave(marshal);
                default:
                    return Walking.IsAtCrossing(marshal) && GoToFire(marshal);
            }
        }

        /// <summary>On to the next fire, or home.</summary>
        private bool Leave(Figure marshal)
        {
            if (GoToFire(marshal)) return true;
            var home = _city.Building(marshal.Building);
            marshal.Action = FigureAction.RoamingOnDuty + 1;
            if (!home.HasRoad || !walking.Head(marshal, home.Road)) _city.FigureStore.ClearRoute(marshal);
            return true;
        }

        private bool GoToFire(Figure marshal)
        {
            var ruin = _city.Buildings()
                .Where(b => b.Type == BuildingCatalog.BurningRuin && b.HasRoad && b.DaysBurning < BurningDays && Distance(marshal, b) <= MarshalSight)
                .Where(b => b.Marshal == 0 || b.Marshal == marshal.Id || !IsFighting(b.Marshal, b.Id))
                .OrderBy(b => Distance(marshal, b)).FirstOrNull();
            if (ruin is not { } fire || !walking.Head(marshal, fire.Road)) return false;
            marshal.Action = GoingToFire;
            marshal.Target = fire.Id;
            fire.Marshal   = marshal.Id;
            return true;
        }

        private bool IsFighting(int id, int ruin) =>
            _city.Figure(id) is { InUse: true, Type: Marshal, Action: GoingToFire or AtFire } marshal && marshal.Target == ruin;

        private bool IsBurning(int id) =>
            _city.Building(id) is { InUse: true, Type: BuildingCatalog.BurningRuin, DaysBurning: < BurningDays };

        private static int Distance(Figure figure, Building building) =>
            Math.Max(Math.Abs(figure.At.X - building.X), Math.Abs(figure.At.Y - building.Y));
    }
}
