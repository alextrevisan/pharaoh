using System.Linq;
using Pharaoh.Core.State;

namespace Pharaoh.Core.Simulation
{
    /// <summary>Those who push a cart with a load of one resource, and the images of what they push.</summary>
    internal static class Carts
    {
        public const int Man = FigureType.DeliveryMan, ManImage = 3235, Load = 100;
        private const int SmallLoad = 200, MediumLoad = 400;

        private const int First = 5459, ImagesPerCart = 8, EmptySledge = 75, Sizes = 3;
        private const int Bricks = 12, Chariot = 28, Sandstone = 30, Marble = 35;
        // Those of the expansion are in another archive.
        private const int FirstOfExpansion = 20884 + 972;
        // The carts come in the order of the resources, in three sizes, except for what goes one by one on a sledge.
        private static readonly int[] OnSledges = [Bricks, 24, 25, 26, 27, Sandstone, Marble];
        // One for each direction, as in the saved games.
        internal static readonly (sbyte X, sbyte Y)[] Offsets = [(13, -7), (18, -1), (12, 7), (0, 11), (-13, 6), (-18, -1), (-13, -7), (0, -12)];

        // The carts are drawn a bit to the left of the man and with his hands, not his feet, on the ground of theirs. Only
        // with him facing this side of the view they go over him.
        internal const int Left = 2, Raised = 10, InFront = 3;

        /// <summary>Puts in front of the man the cart for what he carries, on the side he faces.</summary>
        public static void Show(Figure man) => Show(man, man.Amount);

        /// <summary>The same with another amount. Sledges are pulled, so they go behind.</summary>
        public static void Show(Figure man, int amount)
        {
            int side = man.Direction % ImagesPerCart;
            man.CartImage  = (man.Resource > Sandstone && amount > 0 ? FirstOfExpansion + ImagesPerCart * (Sizes * (man.Resource - Sandstone - 1) + SizeOf(man.Resource, amount))
                : First + ImagesPerCart * CartFor(man.Resource, amount)) + side;
            man.CartOffset = Offsets[OnSledges.Contains(man.Resource) ? (side + ImagesPerCart / 2) % ImagesPerCart : side];
        }

        /// <summary>It is pulled, and so it goes behind.</summary>
        internal static bool IsOnSledge(int resource) => OnSledges.Contains(resource);

        private static int SizeOf(int resource, int amount) => OnSledges.Contains(resource) || amount <= SmallLoad ? 0 : amount <= MediumLoad ? 1 : 2;

        /// <summary>Position among the images of the carts, where the first one is empty.</summary>
        internal static int CartFor(int resource, int amount)
        {
            bool isSledge = OnSledges.Contains(resource);
            if (amount == 0) return isSledge ? EmptySledge : 0;

            int before = Enumerable.Range(1, resource - 1).Sum(other => OnSledges.Contains(other) ? 1 : Sizes);
            if (resource > Chariot) before++; // the empty sledge is in the middle
            return 1 + before + SizeOf(resource, amount);
        }
    }
}
