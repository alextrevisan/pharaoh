using System;
using System.IO;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Pharaoh.Core.Simulation;
using Xunit;

namespace Core.Tests;

/// <summary>What the player may do with the buildings, or know about them, that the original does not offer.</summary>
public class BuildingChoicesTests
{
    private static void Pass(CityLife life, int days)
    {
        for (int i = 0; i < days * SavedCity.StepsPerDay; i++) life.Advance();
    }

    private static (SavedCity City, CityLife Life, Construction Construction) Mine()
    {
        var village = CityLifeTests.Village();
        village.Life.SharesLabor = true;
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(village.Construction, BuildingCatalog.GoldMine, 5, 8));
        Pass(village.Life, 40);
        return village;
    }

    [Fact]
    public void NobodyWorksInAClosedBuildingUntilItOpensAgain()
    {
        var (city, life, _) = Mine();
        var mine = city.Buildings().Single(b => b.Type == BuildingCatalog.GoldMine);
        Assert.True(mine.Workers > 0);
        Assert.False(life.Commands.IsClosedAt(5, 8));

        life.Commands.CloseAt(6, 9, true);
        Assert.Equal(0, mine.Workers);
        int needed = city.MissingWorkers;
        Pass(life, 40);
        Assert.Equal(0, mine.Workers);
        Assert.Equal(0, needed); // nobody is missed there

        using var file = new MemoryStream();
        city.File.Write(file);
        file.Position = 0;
        var again = SavedCity.From(SaveFile.Read(file)!)!;
        Assert.True(new CityLife(again, CityLifeTests.CityModels, seed: 1).Commands.IsClosedAt(5, 8));

        life.Commands.CloseAt(5, 8, false);
        Assert.True(mine.Workers > 0);
    }

    [Fact]
    public void HousesAndRoadsCannotClose()
    {
        var (_, life, _) = Mine();
        Assert.Null(life.Commands.IsClosedAt(8, 11));
        Assert.Null(life.Commands.IsClosedAt(8, 10));
        Assert.Null(life.Commands.IsClosedAt(-1, 0));
    }

    [Fact]
    public void WhatIsThereCanBeBuiltAgain()
    {
        var (city, life, _) = Mine();
        var scene = new CityScene(city, CityLifeTests.CityModels, new Random(1));
        Assert.Equal(BuildingCatalog.GoldMine, Copying.ToolAt(scene, 6, 9)?.Kind?.Type);
        Assert.Null(life.Commands.ToolAt(6, 9)); // not in a mission that does not allow it
        Assert.Equal(BuildTool.House, life.Commands.ToolAt(8, 11));
        Assert.Equal(BuildTool.Road, life.Commands.ToolAt(8, 10));
        Assert.Null(life.Commands.ToolAt(30, 30));
        Assert.Null(life.Commands.ToolAt(-1, 0));
    }

    [Fact]
    public void TheOverlaysThatTheOriginalLacksTellAboutEachBuilding()
    {
        var (city, life, _) = Mine();
        var mine = city.Buildings().Single(b => b.Type == BuildingCatalog.GoldMine);
        life.View.Choose(Overlay.Employment);
        int employees = CityLifeTests.CityModels[BuildingCatalog.GoldMine].Employees;
        Assert.Equal([mine.Workers, employees], life.View.TipAt(5, 8)!.Value.Values);
        Assert.Null(life.View.TipAt(8, 11));
        life.View.Choose(Overlay.Efficiency);
        Assert.StartsWith("Working at", life.View.TipAt(5, 8)?.Words);
        life.View.Choose(Overlay.Mood);
        Assert.StartsWith("Mood", life.View.TipAt(8, 11)?.Words);
        Assert.Null(life.View.TipAt(5, 8));

        life.View.Choose(Overlay.Closed);
        Assert.Null(life.View.TipAt(5, 8));
        var drawn = CityScene.SquareFrom(mine).Single(at => city.Map.IsDrawn(at.X, at.Y));
        Assert.NotEqual(city.Map.ImageAt(drawn.X, drawn.Y), life.View.ImageAt(drawn.X, drawn.Y));
        life.Commands.CloseAt(5, 8, true);
        Assert.Equal("Disabled", life.View.TipAt(5, 8)?.Words);
        Assert.Equal(city.Map.ImageAt(drawn.X, drawn.Y), life.View.ImageAt(drawn.X, drawn.Y));
        Assert.All(OverlayMenu.Others.Items, overlay => Assert.NotNull(OverlayMenu.NameOf((int)overlay)));
    }

    [Fact]
    public void AProducerThatStopsIsLessAndLessEfficient()
    {
        var (city, life, _) = Mine();
        life.View.Choose(Overlay.Efficiency);
        int before = Share();
        life.Commands.CloseAt(5, 8, true);
        Pass(life, 48);
        Assert.InRange(Share(), 1, before - 1);

        int Share() => (int)life.View.TipAt(5, 8)!.Value.Values.Single();
    }

    /// <summary>Without food there is a line of text instead of the first row, and without traders there is nothing else.</summary>
    [Fact]
    public void TheReportOfABazaarHasARowOfFoodsAndAnotherOfGoods()
    {
        var (city, life, construction) = Mine();
        Assert.Equal(BuildResult.Done, CityLifeTests.Place(construction, BuildingCatalog.Bazaar, 12, 8));
        var bazaar = city.Buildings().Single(b => b.Type == BuildingCatalog.Bazaar);
        bazaar.Workers = 0;
        Assert.Equal((1, 0, true), Shape());
        bazaar.Workers = 5;
        Assert.Equal((1, 1, true), Shape());
        foreach (int food in Enumerable.Range(1, Building.FoodKinds)) bazaar.AddToBazaar(food, 100);
        Assert.Equal((0, 2, true), Shape());

        (int, int, bool) Shape() => life.Records.ReportOn(12, 8) is var report ? (report.Text.Count, report.Stocks.Count, report.IsBazaar) : default;
    }

    [Fact]
    public void OrdersGoFromOneStoreToAnother()
    {
        var file = SaveFile.Create();
        var all  = file[113];
        StorageOrders from = new(all, 1), to = new(all, 2);
        from.Create(7, null);
        to.Create(8, null);
        from[3] = StorageOrder.Get;
        from.ChangeLimit(3, -2);
        to.Paste(from.Copy());
        Assert.Equal((StorageOrder.Get, from.LimitOf(3)), (to[3], to.LimitOf(3)));
        Assert.Equal(8, BitConverter.ToInt32(all, 2 * StorageOrders.Size + 4)); // still those of its own building
    }

    [Fact]
    public void TheHousesOfEachLevelAddUp()
    {
        var (city, life, _) = CityLifeTests.Village();
        Assert.Equal(city.Population, life.Records.Houses.Sum(each => each.People));
        Assert.Equal(city.Buildings().Count(b => b is { IsHouse: true, Population: > 0 }), life.Records.Houses.Sum(each => each.Houses));
        Assert.InRange(life.Records.HighestProsperity, 0, 100);
    }

    [Fact]
    public void MarkedPlacesStayInTheSavedGame()
    {
        var (city, _, _) = CityLifeTests.Village();
        Assert.Null(city.BookmarkAt(0));
        city.SetBookmark(0, 12, 7);
        city.SetBookmark(3, 1, 2);
        city.SetBookmark(1, -5, 2); // out of the map
        city.SetBookmark(SavedCity.Bookmarks, 3, 3);
        Assert.Equal([(12, 7), null, null, (1, 2)], Enumerable.Range(0, SavedCity.Bookmarks).Select(city.BookmarkAt));
    }

    [Fact]
    public void OnlyTheLastSavesAreKept()
    {
        string folder = Directory.CreateTempSubdirectory().FullName, path = Path.Combine(folder, "autosave.sav");
        try
        {
            for (int i = 1; i <= 5; i++)
            {
                SaveRotation.MakeRoom(path, 3);
                File.WriteAllText(path, $"{i}");
            }
            Assert.Equal(["autosave.sav", "autosave_1.sav", "autosave_2.sav"], Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
            Assert.Equal(["5", "4", "3"], Enumerable.Range(0, 3).Select(age => File.ReadAllText(SaveRotation.NameOf(path, age))));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
