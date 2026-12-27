using System.Collections.Generic;
using Pharaoh.Core.GameData;

namespace Pharaoh.Core.Simulation
{
    public enum SoldierKind { Infantry, Archers, Charioteers }

    /// <summary>What the player sees of a company, and what it may be told to do.</summary>
    public sealed class CompanyOrders
    {
        private readonly SavedCity _city;
        private readonly Army _army;
        private readonly int _number;

        internal CompanyOrders(SavedCity city, Army army, int number) => (_city, _army, _number) = (city, army, number);

        private Company Company => _city.Company(_number);

        public int Number => _number;
        /// <summary>It was not disbanded meanwhile.</summary>
        public bool Exists     => Company.IsOurs;
        /// <summary>Line of its name in the section of texts about companies.</summary>
        public int Name        => Company.Name;
        public SoldierKind Kind => Company.SoldierType switch
        {
            Army.Archer     => SoldierKind.Archers,
            Army.Charioteer => SoldierKind.Charioteers,
            _               => SoldierKind.Infantry,
        };
        public int Count       => Company.Count;
        /// <summary>From 0 to 100.</summary>
        public int Health      => Company.Health;
        /// <summary>From 0 to 100.</summary>
        public int Morale      => Company.Morale;
        /// <summary>From 0 to 100.</summary>
        public int Experience  => Company.Experience;
        public bool IsHome     => Company.Post == Company.Home;
        public bool IsCursed   => Company.IsCursed;
        /// <summary>It fights far away for the kingdom.</summary>
        public bool IsAway     => Company.IsAway;
        /// <summary>It is in a transport.</summary>
        public bool IsAboard   => Company.Ship > 0;
        /// <summary>It is one of those that go when the troops for the kingdom leave.</summary>
        public bool IsChosen   { get => Company.IsChosen; set => _army.Choose(_number, value); }
        /// <summary>What it was told to do, whichever way its lines go across the map.</summary>
        public Formation Order => Company.Formation switch
        {
            Formation.Row         => Formation.Column,
            Formation.LooseColumn => Formation.LooseRow,
            Formation.Charge when Kind != SoldierKind.Charioteers => Formation.Nearby,
            var formation         => formation,
        };
        public Formation Formation => Company.Formation;
        /// <summary>What it may be told to do. Only chariots charge, and they do not spread out.</summary>
        public IReadOnlyList<Formation> Orders => Kind == SoldierKind.Charioteers
            ? [Formation.Column, Formation.Charge, Formation.Nearby, Formation.MopUp] : [Formation.Column, Formation.LooseRow, Formation.Nearby, Formation.MopUp];
        /// <summary>The chariots have to rest after they charge.</summary>
        public bool CanTake(Formation order) => order != Formation.Charge || !Company.IsWinded;
        /// <summary>What its standard looks like.</summary>
        public VisibleStandard Standard => _army.StandardOf(_number);
        public (int X, int Y) Place => Company.Post;

        /// <summary>False if it does not obey. The reason comes as a warning.</summary>
        public bool Send(int x, int y) => _army.Send(_number, x, y);
        public bool Recall()           => _army.Recall(_number);
        /// <summary>It is in its fort, and may go again to where it was before it was called back.</summary>
        public bool CanGoBack          => _army.CanGoBack(_number);
        public bool GoBack()           => _army.GoBack(_number);
        public void Form(Formation formation) => _army.SetFormation(_number, formation);
    }
}
