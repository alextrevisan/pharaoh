using System;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>What a mission gets from the ones before it on the same ground.</summary>
    public enum Heritage { None, Valley, Alexandria }

    /// <summary>
    /// The monuments that stay for the missions that come later in the same place: the tombs of the valley, and in Alexandria
    /// the mausoleum, the Library and the Pharos. As in the original, what the last city had of each kind counts as finished.
    /// The best soldiers go to the next mission too, if it is a continuation.
    /// </summary>
    public sealed class Heirlooms
    {
        // The missions from which each one is there.
        private const int MediumTombFrom = 40, LargeTombFrom = 41, SecondAlexandria = 51;
        private const string MausoleumFile = "MausCarryover";
        private const int FirstImage = 200;

        private sealed record Heirloom((int X, int Y, int Size)[] Parts, (int X, int Y) Origin, bool IsTurned);

        private readonly Dictionary<int, Heirloom> _all = [];
        private Veterans[] _veterans = [];

        /// <summary>Remembers the best soldiers of a city that was won and, if they stay for later missions, its monuments.</summary>
        public void Take(SavedCity city, bool leavesMonuments = true)
        {
            _veterans = Veterans.Of(city.OwnCompanies());
            if (!leavesMonuments) return;
            foreach (var whole in city.Buildings().Where(b => b.InUse && b.Level == 0 && CountOf(b.Type) > 0))
            {
                var parts = Enumerable.Range(whole.Id, CountOf(whole.Type)).Select(city.Building).ToArray();
                if (parts.All(part => part.InUse && part.Type == whole.Type))
                    _all[whole.Type] = new Heirloom([.. parts.Select(part => (part.X, part.Y, (int)part.Size))], whole.Origin, whole.Type == BuildingCatalog.Mausoleum && whole.IsTurned);
            }
        }

        /// <summary>Puts in a city that starts now the monuments that its mission has, and has the soldiers wait for a fort.</summary>
        public void GiveTo(SavedCity city, Heritage heritage, bool keepsTroops = false)
        {
            city.Await(keepsTroops ? _veterans : []);
            var scene = new CityScene(city, new BuildingModels(), new Random());
            foreach (var (type, heirloom) in _all.Where(each => IsIn(each.Key, heritage, city.File.Mission)).OrderBy(each => each.Key).ToArray())
            {
                var cells = heirloom.Parts.SelectMany(part => Enumerable.Range(0, part.Size * part.Size).Select(i => (X: part.X + i % part.Size, Y: part.Y + i / part.Size))).ToArray();
                if (cells.Any(at => !city.Map.Contains(at.X, at.Y) || city.BuildingAt(at.X, at.Y) != 0) || city.NewBuildings(heirloom.Parts.Length) is not { } parts) continue;
                new Construction(city.Map, scene.Models, city).Prepare(cells);
                for (int i = 0; i < parts.Length; i++)
                {
                    var part = parts[i];
                    var (x, y, size) = heirloom.Parts[i];
                    part.Create(type, x, y, size, city.Map);
                    if (RoyalTomb.OfType(type) is { } tomb) part.StartInTomb(i, 0, tomb.Parts[i], city.Map.RandomAt(x, y) % 5);
                    else part.StartInSite(i, 0);
                    if (i > 0) (part.Previous, parts[i - 1].Next) = (parts[i - 1].Id, part.Id);
                    part.Inherit(heirloom.Origin, heirloom.IsTurned);
                    foreach (var at in CityScene.SquareFrom(part)) city.SetBuildingAt(at.X, at.Y, part.Id);
                }
                Show(scene, parts, heirloom.IsTurned);
            }
        }

        private static bool IsIn(int type, Heritage heritage, int mission) => heritage switch
        {
            Heritage.Valley     => type == BuildingCatalog.SmallTomb || type == BuildingCatalog.MediumTomb && mission >= MediumTombFrom || type == BuildingCatalog.LargeTomb && mission >= LargeTombFrom,
            Heritage.Alexandria => type == BuildingCatalog.Mausoleum || type is BuildingCatalog.GreatLibrary or BuildingCatalog.Pharos && mission == SecondAlexandria,
            _                   => false,
        };

        private static int CountOf(int type) => type switch
        {
            BuildingCatalog.Mausoleum                                                              => Mausoleum.Parts.Count,
            BuildingCatalog.SmallTomb or BuildingCatalog.MediumTomb or BuildingCatalog.LargeTomb => RoyalTomb.OfType(type)!.Parts.Count,
            BuildingCatalog.GreatLibrary or BuildingCatalog.Pharos                                => AlexandrianWorks.CountOf(AlexandrianMonument.OfType(type)!),
            _                                                                                      => 0,
        };

        private static void Show(CityScene scene, Building[] parts, bool isTurned)
        {
            var whole = parts[0];
            if (RoyalTomb.OfType(whole.Type) != null) new RoyalTombs(scene, null!, null!, null!).ShowInherited(whole);
            else if (AlexandrianMonument.OfType(whole.Type) != null) new AlexandrianWorks(scene, null!, null!, null!).ShowInherited(whole);
            else
            {
                // The walls have a file of their own, and the yard has that of the mausoleum of the scenario.
                var mausoleum = Mausoleum.All.First(each => scene.Map.Site.Contains(each.Extra));
                foreach (var part in parts)
                    scene.Show(part, part.Level < Mausoleum.Pieces ? new GameImage(MausoleumFile, FirstImage + part.Level * 2 + (isTurned ? 0 : 1)) : mausoleum.ImageOf(Mausoleum.Parts[part.Level].Kind, isTurned));
            }
        }
    }
}
