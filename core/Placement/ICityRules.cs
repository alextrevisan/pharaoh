using System.Collections.Generic;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Placement
{
    /// <summary>
    /// What the city has to say about what is built in it and cleared from it. A member that is not answered refuses nothing, since
    /// there may be no city yet, only a map.
    /// </summary>
    public interface ICityRules
    {
        /// <summary>Someone stands in the cell, which stops buildings but not roads and plots.</summary>
        bool IsOccupied(int x, int y) => false;
        /// <summary>All the cells of the monument that is in a cell, or null.</summary>
        IReadOnlyCollection<(int X, int Y)>? MonumentAt(int x, int y) => null;
        /// <summary>What is in the cell may never be cleared.</summary>
        bool IsIndestructible(int x, int y) => false;
        /// <summary>The city has a building of this type. Null if nobody knows, and then nothing is refused for it.</summary>
        bool? HasBuilding(int type) => null;
        /// <summary>The army has all the forts it may have.</summary>
        bool HasAllForts => false;
        /// <summary>The city has all the docks it may have.</summary>
        bool HasAllDocks => false;
        /// <summary>There is no room for the warships of another wharf.</summary>
        bool HasAllWarshipWharves => false;
        /// <summary>Why the city cannot build this obelisk now, or null.</summary>
        BuildResult? WhyNoObelisk(Obelisk obelisk) => null;
        /// <summary>Why the city cannot build a sun temple now, or null.</summary>
        BuildResult? WhyNoSunTemple() => null;
        /// <summary>The city has the sandstone that a mausoleum takes to begin.</summary>
        bool HasSandstoneForMausoleum => true;
        /// <summary>The corner of the ferry landing in the cell, if it has none on the other bank.</summary>
        (int X, int Y)? LoneFerryAt(int x, int y) => null;
        /// <summary>How fertile the floodplain is there, up to 100, or null if that is not known.</summary>
        int? FertilityAt(int x, int y) => null;
        /// <summary>The image of the floodplain where there is nothing on it, or null if the ground stays as the map was opened.</summary>
        GameImage? LandAt((int X, int Y) at) => null;
    }

    /// <summary>The rules before the city lives, when all that may be known is how fertile its land is.</summary>
    public sealed class BareCity(SavedCity? city = null) : ICityRules
    {
        int? ICityRules.FertilityAt(int x, int y) => city?.Land.FertilityAt(x, y);
    }
}
