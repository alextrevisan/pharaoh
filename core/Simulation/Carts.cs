namespace Pharaoh.Core.Simulation
{
    /// <summary>Those who push a cart with a load of one resource, and the images of what they push.</summary>
    internal static class Carts
    {
        public const int Man = 4, ManImage = 3235, Load = 100;
        private const int MediumLoad = 400;

        private const int First = 5459, Gold = 5931, ImagesPerCart = 8; // empty, and then those of each resource
        // One for each direction, as in the saved games.
        private static readonly (sbyte X, sbyte Y)[] Offsets = [(13, -7), (18, -1), (12, 7), (0, 11), (-13, 6), (-18, -1), (-13, -7), (0, -12)];

        /// <summary>Puts in front of the man the cart for what he carries, on the side he faces.</summary>
        public static void Show(Figure man)
        {
            int side = man.Direction % ImagesPerCart;
            man.CartImage = side + (man.Amount == 0 ? First : man.Resource == Building.Gold ? Gold
                // Each resource has three sizes of cart.
                : First + ImagesPerCart * (man.Resource * 3 - 2 + (man.Amount <= Load ? 0 : man.Amount <= MediumLoad ? 1 : 2)));
            man.CartOffset = Offsets[side];
        }
    }
}
