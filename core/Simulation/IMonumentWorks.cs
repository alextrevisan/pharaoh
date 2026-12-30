using System;
using System.Collections.Generic;
using Pharaoh.Core.GameData;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The works on a kind of monument, from the ground that the player marks to the end.</summary>
    internal interface IMonumentWorks
    {
        /// <summary>The first part of each one, which stands for the whole.</summary>
        IEnumerable<Building> All { get; }
        /// <summary>The number that scenarios ask for it with.</summary>
        int NumberOf(Building whole);
        /// <summary>What it is worth for the rating of the monuments.</summary>
        int PointsOf(Building whole);
        /// <summary>From 0 to 100.</summary>
        int ProgressOf(Building whole);

        /// <summary>This type, of a building or of the menu, is one of its monuments.</summary>
        bool Has(int type);
        /// <summary>There may be another of this type, which is one of its own: as many as the scenario asks for, or only one of some kinds.</summary>
        bool CanBuild(int type);
        /// <summary>Makes the parts of one that was just put on the map, if the cells are those of a new one. False if it is made like any other building.</summary>
        bool Build(int type, IReadOnlyCollection<(int X, int Y)> cells);
        /// <summary>The part goes, with all the others unless the player clears them one by one.</summary>
        void Remove(Building part);
        /// <summary>The cells of all that goes when the player clears a part.</summary>
        IReadOnlyCollection<(int X, int Y)> CellsOf(Building part);
        /// <summary>One is done. It says how the names of the messages about it begin.</summary>
        event Action<string>? Finished;

        /// <summary>A camp has a peasant to spare. False if there is nothing to do.</summary>
        bool SendPeasant(Building camp) => false;
        bool HasPeasant(Figure peasant) => false;
        void MovePeasant(Figure peasant, Func<bool> isNeededInFarms) { }

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        bool Send(Building guild, int type, int image);
        bool Employs(Figure figure);
        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        bool Move(Figure figure, int walkingImage);
    }
}
