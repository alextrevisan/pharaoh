using System;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.State
{
    /// <summary>What the gods feel and did, the festivals for them and the temple complex of one.</summary>
    internal sealed class GodsRecord
    {
        // What they feel, five numbers for each fact, and the months since the last festival of each god.
        private const int FeelingsAt = 36200, FestivalsAt = 36280, HighestFeeling = 100;
        private const int HasSquareAt = 37356, SquareAt = 37240;
        // What the original keeps about the temple complex: whether there is one, how finished it is, its first hall, and ten if it is of Bast.
        private const int HasComplexAt = 0x8E50, ComplexStageAt = 0x8E62, ComplexAt = 0x9104, ComplexOfBastAt = 0x9368;
        private const int FinishedComplex = 2, OfBast = 10;

        private readonly byte[] _data, _help;

        public GodsRecord(byte[] data, byte[] help) => (_data, _help) = (data, help);

        public int DivineOf(Divine fact, int god) => (sbyte)_data[FeelingsAt + (int)fact + god];
        public void SetDivine(Divine fact, int god, int value) => _data[FeelingsAt + (int)fact + god] = (byte)Math.Clamp(value, 0, HighestFeeling);

        public int MonthsSinceFestival(int god) => _data.Int(FestivalsAt + god * 4);
        public void SetMonthsSinceFestival(int god, int months) => _data.SetInt(FestivalsAt + god * 4, months);

        /// <summary>One of the numbers about festivals.</summary>
        public int FestivalOf(FestivalFact fact) => _data.Int((int)fact);
        public void SetFestival(FestivalFact fact, int value) => _data.SetInt((int)fact, value);

        /// <summary>The north corner of the festival square, or null if there is none.</summary>
        public (int X, int Y)? Square
        {
            get => _data.Short(HasSquareAt) != 0 ? (_data.Int(SquareAt), _data.Int(SquareAt + 4)) : null;
            set
            {
                _data.SetShort(HasSquareAt, value != null ? 1 : 0);
                _data.SetInt(SquareAt, value?.X ?? -1);
                _data.SetInt(SquareAt + 4, value?.Y ?? -1);
            }
        }

        // Where each effect of the gods is, and whether it takes two bytes instead of four.
        private static (int At, bool IsShort) PlaceOf(DivineEffect effect) => effect switch
        {
            DivineEffect.DearExports      => (36772, false),
            DivineEffect.StrikesEnemies   => (36776, false),
            DivineEffect.NoTrade          => (37260, false),
            DivineEffect.MoreTrade        => (37724, true),
            DivineEffect.MuchLessTrade    => (37726, true),
            DivineEffect.LessTrade        => (37728, true),
            DivineEffect.ProtectsSoldiers => (37732, false),
            DivineEffect.DoubleHarvest    => (37740, false),
            _                             => (37744, false),
        };

        /// <summary>For how many months the effect lasts. Those about a harvest or a flood last until it comes.</summary>
        public int MonthsOf(DivineEffect effect)
        {
            var (at, isShort) = PlaceOf(effect);
            return isShort ? _data.Short(at) : _data.Int(at);
        }

        public void SetMonthsOf(DivineEffect effect, int months)
        {
            var (at, isShort) = PlaceOf(effect);
            if (isShort) _data.SetShort(at, months);
            else _data.SetInt(at, months);
        }

        /// <summary>For how many steps more a god helps to build the monuments.</summary>
        public int StepsOfHelp { get => _help.Int(); set => BitConverter.TryWriteBytes(_help, value); }

        /// <summary>The houses do not forget the services today: Bast has them last twice as long.</summary>
        public bool KeepsServices { get => _data.Int(ComplexOfBastAt) != 0; set => _data.SetInt(ComplexOfBastAt, value ? OfBast : 0); }

        /// <summary>Keeps which temple complex there is, by its first hall, or that there is none.</summary>
        public void NoteComplex(Building? first)
        {
            _data.SetShort(HasComplexAt, first == null ? 0 : 1);
            _data.SetShort(ComplexStageAt, first == null ? 0 : FinishedComplex);
            _data.SetInt(ComplexAt, first?.Id ?? 0);
            KeepsServices = first?.Type == BuildingCatalog.LastComplex;
        }
    }

    /// <summary>What the city keeps about each god, by its place in the saved game.</summary>
    internal enum Divine { Deserved = 0, Mood = 10, Anger = 20, Kindness = 1158 }

    /// <summary>
    /// Where the city keeps what it knows about festivals. The joy and the glow are how many months the last festivals
    /// still make the next one worth less.
    /// </summary>
    internal enum FestivalFact
    {
        MonthsSince = 36196, ChosenGod = 36552, ChosenSize = 36556, Size = 36560, MonthsLeft = 36564, God = 36568,
        Cost = 36572, Beer = 36584, LacksBeer = 36588, Joy = 36608, Glow = 36612,
    }

    /// <summary>What the gods did that lasts. The first ones are counted in months.</summary>
    internal enum DivineEffect { DearExports, NoTrade, MoreTrade, MuchLessTrade, LessTrade, StrikesEnemies, ProtectsSoldiers, DoubleHarvest, DeadlyFlood }
}
