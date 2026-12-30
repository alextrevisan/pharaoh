using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.GameData;
using Pharaoh.Core.Placement;
using Xunit;

public class MonumentLayoutsTests
{
    // The count, the first three cells and the last, held at 0, 0.
    private static readonly (int Type, int Count, (int, int) First, (int, int) Second, (int, int) Third, (int, int) Last)[] Laid =
    [
        (183, 40, (-2, -4), (-1, -4), (0, -4), (1, 5)),
        (10183, 84, (-4, -6), (-3, -6), (-2, -6), (1, 7)),
        (50183, 64, (-2, -2), (-1, -2), (0, -2), (5, 5)),
        (60183, 144, (-4, -4), (-3, -4), (-2, -4), (7, 7)),
        (70183, 64, (-2, -2), (-1, -2), (0, -2), (5, 5)),
        (80183, 144, (-4, -4), (-3, -4), (-2, -4), (7, 7)),
        (90183, 256, (-6, -6), (-5, -6), (-4, -6), (9, 9)),
        (130183, 400, (-8, -8), (-7, -8), (-6, -8), (11, 11)),
        (140183, 576, (-10, -10), (-9, -10), (-8, -10), (13, 13)),
        (20183, 64, (-2, -2), (-1, -2), (0, -2), (5, 5)),
        (30183, 144, (-4, -4), (-3, -4), (-2, -4), (7, 7)),
        (40183, 256, (-6, -6), (-5, -6), (-4, -6), (9, 9)),
        (150183, 400, (-8, -8), (-7, -8), (-6, -8), (11, 11)),
        (160183, 576, (-10, -10), (-9, -10), (-8, -10), (13, 13)),
        (100183, 64, (-2, -2), (-1, -2), (0, -2), (5, 5)),
        (110183, 144, (-4, -4), (-3, -4), (-2, -4), (7, 7)),
        (120183, 256, (-6, -6), (-5, -6), (-4, -6), (9, 9)),
        (170183, 400, (-8, -8), (-7, -8), (-6, -8), (11, 11)),
        (180183, 576, (-10, -10), (-9, -10), (-8, -10), (13, 13)),
        (213, 135, (-3, -8), (-2, -8), (-1, -8), (1, 11)),
        (210, 108, (0, 0), (0, 1), (0, 2), (17, 5)),
        (222, 176, (2, 2), (3, 2), (4, 2), (21, 7)),
        (10222, 176, (2, 2), (3, 2), (4, 2), (21, 7)),
        (20222, 176, (2, 2), (3, 2), (4, 2), (21, 7)),
        (229, 221, (3, -7), (4, -7), (3, -6), (5, -6)),
        (234, 225, (5, 2), (6, 2), (5, 3), (6, -8)),
        (235, 562, (-2, -16), (-1, -16), (-2, -15), (-1, -17)),
        (236, 668, (13, 7), (14, 7), (13, 8), (14, -11)),
        (230, 198, (1, 7), (2, 7), (3, 7), (3, -3)),
        (228, 37, (0, 0), (1, 0), (2, 0), (2, 6)),
        (225, 140, (-3, -4), (2, -4), (-3, -3), (4, -2)),
        (227, 225, (-7, -7), (-6, -7), (-5, -7), (7, 7)),
    ];

    [Fact]
    public void TheMouseHoldsEachMonumentAsItDid()
    {
        foreach (var each in Laid)
        {
            var cells = Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(each.Type)!), 0, 0).ToArray();
            Assert.Equal(each, (each.Type, cells.Length, cells[0], cells[1], cells[2], cells[^1]));
            Assert.Equal(cells.Select(cell => (cell.X + 7, cell.Y + 11)), Construction.CellsOf(BuildTool.For(BuildingCatalog.Find(each.Type)!), 7, 11));
        }
    }

    [Fact]
    public void OnlyTheMonumentsHaveOne()
    {
        var monuments = Laid.Select(each => each.Type).ToHashSet();
        foreach (var kind in BuildingCatalog.All)
        {
            bool isOne = monuments.Contains(kind.Type);
            Assert.Equal((kind.Type, isOne, isOne, isOne), (kind.Type, kind.IsMonument, MonumentLayouts.Has(kind.Type), MonumentLayouts.CellsOf(kind.Type) != null));
        }
        Assert.Null(MonumentLayouts.CellsOf(0));
        // Nobody can change the list that everyone gets.
        var list = Assert.IsAssignableFrom<IList<(int X, int Y)>>(MonumentLayouts.CellsOf(BuildingCatalog.Pharos));
        Assert.True(list.IsReadOnly);
    }
}
