using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The best company of a kind from the mission before, whose soldiers come back once there is a fort for them.</summary>
    /// <param name="Soldier">The type of figure of its soldiers.</param>
    /// <param name="Name">Line of its name in the section of texts about companies.</param>
    internal readonly record struct Veterans(int Soldier, int Name, int Experience, int Count)
    {
        /// <summary>The most experienced of each kind and, among those that know the same, the largest.</summary>
        public static Veterans[] Of(IEnumerable<Company> companies) => companies.GroupBy(company => company.SoldierType)
            .Select(kind => kind.OrderByDescending(company => company.Experience).ThenByDescending(company => company.Count).First())
            .Where(best => best.Count > 0).Select(best => new Veterans(best.SoldierType, best.Name, best.Experience, best.Count)).ToArray();
    }

    /// <summary>
    /// Those who have not come back yet, in the saved game. The original only saves the name and the experience of the
    /// infantry, and forgets the rest. The others go in the bytes that it leaves unused.
    /// </summary>
    internal readonly struct WaitingVeterans(byte[] record)
    {
        private const int NameAt = 4, ArchersAt = 5, CountAt = 7, ExperienceAt = 8, CharioteersAt = 10, End = 12;
        private const byte NoName = 0xff;
        private const int MostNames = 8, MostExperience = 100;
        // Of the others: the count, the name and the experience, in this order, and a bit that is always there.
        private const int CountBits = 5, NameBits = 3, ExperienceBits = 7, Present = 1 << 15;

        public Veterans? this[int soldier]
        {
            get
            {
                if (record.Length < End) return null;
                int packed = soldier == FigureType.Infantryman ? 0 : BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(PlaceOf(soldier)));
                var found  = soldier == FigureType.Infantryman ? new Veterans(soldier, record[NameAt], BinaryPrimitives.ReadInt16LittleEndian(record.AsSpan(ExperienceAt)), record[CountAt])
                    : new Veterans(soldier, packed >> CountBits & MostNames - 1, packed >> CountBits + NameBits & (1 << ExperienceBits) - 1, (packed & Present) == 0 ? 0 : packed & (1 << CountBits) - 1);
                return found is { Name: < MostNames, Experience: >= 0 and <= MostExperience, Count: > 0 and <= Company.Most } ? found : null;
            }
        }

        public IEnumerable<Veterans> All
        {
            get
            {
                var all = this;
                return new[] { FigureType.Infantryman, FigureType.Archer, FigureType.Charioteer }.Select(soldier => all[soldier]).OfType<Veterans>();
            }
        }

        public void Clear()
        {
            foreach (int soldier in new[] { FigureType.Infantryman, FigureType.Archer, FigureType.Charioteer }) Remove(soldier);
        }

        public void Remove(int soldier)
        {
            if (record.Length < End) return;
            if (soldier == FigureType.Infantryman) (record[NameAt], record[CountAt], record[ExperienceAt], record[ExperienceAt + 1]) = (NoName, 0, NoName, NoName);
            else BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(PlaceOf(soldier)), 0);
        }

        public void Add(Veterans company)
        {
            if (record.Length < End) return;
            if (company.Soldier == FigureType.Infantryman)
            {
                (record[NameAt], record[CountAt]) = ((byte)company.Name, (byte)company.Count);
                BinaryPrimitives.WriteInt16LittleEndian(record.AsSpan(ExperienceAt), (short)company.Experience);
            }
            else BinaryPrimitives.WriteUInt16LittleEndian(record.AsSpan(PlaceOf(company.Soldier)),
                (ushort)(Present | company.Experience << CountBits + NameBits | company.Name << CountBits | company.Count));
        }

        private static int PlaceOf(int soldier) => soldier == FigureType.Archer ? ArchersAt : CharioteersAt;
    }
}
