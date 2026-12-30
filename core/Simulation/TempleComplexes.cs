using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The temple complex of the city: its three halls, which are buildings chained to the first one, and what is added to it.</summary>
    internal class TempleComplexes(CityScene scene)
    {
        private readonly SavedCity _city = scene.City;

        /// <summary>The first hall, which stands for the whole. There is never another complex.</summary>
        public Building? Whole => _city.Buildings().Where(b => TempleComplex.Has(b.Type) && b.Previous == 0).FirstOrNull();

        /// <summary>The city has a complex of the god, with this much added to it.</summary>
        public static bool IsOf(SavedCity city, int god, int upgrades = 0) => city.Buildings()
            .Any(b => b.Type == BuildingCatalog.FirstComplex + god && b.Previous == 0 && (b.Altars & upgrades) == upgrades);

        private const int Altar = TempleComplex.HasAltar, Oracle = TempleComplex.HasOracle;
        private const int UsualShare = 25, SmallShare = 20;
        private const int LessWages = 2;
        /// <summary>What teachers and embalmers use of what they usually would, as a percentage.</summary>
        private const int SavedMaterial = 60;

        /// <summary>What a hundred people eat in a month. Bast feeds them better, and so does the altar of Osiris.</summary>
        public static int FoodShare(SavedCity city) => IsOf(city, Gods.Bast) || IsOf(city, Gods.Osiris, Altar) ? SmallShare : UsualShare;

        /// <summary>The oracle of Osiris doubles the fish and the game of each load, and the herds come back twice as fast.</summary>
        public static bool GivesGame(SavedCity city) => IsOf(city, Gods.Osiris, Oracle);

        /// <summary>The oracle of Ra has people content with less than what the kingdom pays.</summary>
        public static int ExpectedWages(SavedCity city) => city.Workforce.UsualWages - (IsOf(city, Gods.Ra, Oracle) ? LessWages : 0);

        /// <summary>Ptah helps some of the makers, and his altar those who work with stone, bricks and wood.</summary>
        public static bool HelpsMaker(SavedCity city, int type) => type switch
        {
            BuildingCatalog.ClayPit or BuildingCatalog.Weaver or BuildingCatalog.Jeweler or BuildingCatalog.GoldMine or BuildingCatalog.GemMine or BuildingCatalog.CopperMine
                => IsOf(city, Gods.Ptah),
            BuildingCatalog.StoneQuarry or BuildingCatalog.LimestoneQuarry or BuildingCatalog.GraniteQuarry or BuildingCatalog.SandstoneQuarry or BuildingCatalog.Brickworks
                or BuildingCatalog.CarpentersGuild or BuildingCatalog.BricklayersGuild or BuildingCatalog.StonemasonsGuild or BuildingCatalog.ArtisansGuild
                => IsOf(city, Gods.Ptah, Altar),
            _ => false,
        };

        /// <summary>The papyrus or the linen that is used each time, less of it with the oracle of Ptah or the altar of Seth.</summary>
        public static int MaterialFor(SavedCity city, int type, int usual) =>
            type is BuildingCatalog.ScribalSchool or BuildingCatalog.Library && IsOf(city, Gods.Ptah, Oracle) || type == BuildingCatalog.Mortuary && IsOf(city, Gods.Seth, Altar)
                ? usual * SavedMaterial / 100 : usual;

        /// <summary>The priests of the god of the complex, wherever they come from, keep the peace for Ra with an altar and for Seth with an oracle.</summary>
        public static bool AreGuards(SavedCity city, int god) => god == Gods.Ra && IsOf(city, god, Altar) || god == Gods.Seth && IsOf(city, god, Oracle);
        /// <summary>With both, those of Bast end the misfortune of the houses.</summary>
        public static bool AreHealers(SavedCity city, int god) => god == Gods.Bast && IsOf(city, god, Altar | Oracle);

        /// <summary>There is no complex yet, or it still has no such upgrade. Other buildings do not matter.</summary>
        public bool Allows(int type) => TempleComplex.Has(type) ? Whole == null
            : !TempleComplex.IsUpgrade(type) || Whole is { } complex && (complex.Altars & TempleComplex.FlagOf(type)) == 0;

        /// <summary>Makes the halls of a complex that was just put on the map.</summary>
        public void Build((int X, int Y, int God, bool IsStanding) complex)
        {
            if (_city.BuildingStore.New(TempleComplex.Halls) is not { } halls) return;
            for (int i = 0; i < halls.Length; i++)
            {
                var hall   = halls[i];
                var (x, y) = TempleComplex.HallAt(i, complex.IsStanding);
                hall.Create(BuildingCatalog.FirstComplex + complex.God, complex.X + x, complex.Y + y, TempleComplex.HallSize, scene.Map);
                hall.Level = complex.IsStanding ? TempleComplex.Halls + i : i;
                hall.Side  = complex.IsStanding ? TempleComplex.Standing : 0;
                if (i > 0) (hall.Previous, halls[i - 1].Next) = (halls[i - 1].Id, hall.Id);
            }
            _city.Gods.NoteComplex(halls[0]);
            // The yard belongs to the first hall.
            foreach (var at in CellsOf(halls[0])) _city.BuildingStore.SetAt(at.X, at.Y, halls[0].Id);
            foreach (var hall in halls)
                foreach (var at in hall.Cells()) _city.BuildingStore.SetAt(at.X, at.Y, hall.Id);
        }

        /// <summary>Takes note of the altar and the oracle that are on the map.</summary>
        public void Look()
        {
            if (Whole is { } whole && TempleComplex.Find(scene.Map, whole.X, whole.Y) is { } complex && complex.IsStanding == (whole.Side == TempleComplex.Standing)) whole.Altars = TempleComplex.UpgradesOf(scene.Map, complex);
        }

        public Building FirstOf(Building hall)
        {
            for (int i = 0; i < TempleComplex.Halls && hall.Previous != 0; i++) hall = _city.Building(hall.Previous);
            return hall;
        }

        /// <summary>All the cells of the complex, given its first hall.</summary>
        public static (int X, int Y)[] CellsOf(Building first) =>
            TempleComplex.CellsOf(first.Side == TempleComplex.Standing).Select(cell => (first.X + cell.X, first.Y + cell.Y)).ToArray();

        /// <summary>The halls go together, with their yard.</summary>
        public void Remove(Building hall)
        {
            var first = FirstOf(hall);
            var halls = new List<Building> { first };
            while (halls.Count < TempleComplex.Halls && halls[^1].Next is > 0 and var next) halls.Add(_city.Building(next));
            foreach (var (x, y) in CellsOf(first))
                if (scene.Map.Contains(x, y) && halls.Any(each => each.Id == _city.BuildingAt(x, y))) _city.BuildingStore.SetAt(x, y, 0);
            foreach (var each in halls) each.Delete();
            _city.Gods.NoteComplex(null);
        }
    }
}
