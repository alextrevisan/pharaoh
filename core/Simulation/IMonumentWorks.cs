using System;
using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The works on a kind of monument that peasants and guilds help with.</summary>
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

        /// <summary>A camp has a peasant to spare. False if there is nothing to do.</summary>
        bool SendPeasant(Building camp);
        bool HasPeasant(Figure peasant);
        void MovePeasant(Figure peasant, Func<bool> isNeededInFarms);

        /// <summary>Someone comes out of the guild if there is something to do. False if not.</summary>
        bool Send(Building guild, int type, int image);
        bool Employs(Figure figure);
        /// <summary>One step of someone who works there. False if he has to go back to the guild.</summary>
        bool Move(Figure figure, int walkingImage);
    }
}
