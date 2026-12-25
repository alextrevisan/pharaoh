namespace Pharaoh.Core.GameData
{
    /// <summary>
    /// What a house level needs to stay as it is, in the order of the table of the original. The desirability at which
    /// it goes down and up a level comes first, and what does not depend on it last, such as how much the risks of
    /// malaria, disease and crime grow, and how low that of crime can get. For water, 1 is any kind and 2 is brought by a carrier.
    /// </summary>
    public readonly record struct HouseModel(int DevolvesAt, int EvolvesAt, int Entertainment, int Water, int Religion,
        int Education, int Bazaar, int Dentist, int Magistrate, int Health, int Foods, int Pottery, int Linen, int Luxuries,
        int Beer, int Prosperity, int Capacity, int Tax, int Malaria = 0, int Disease = 0,
        int Crime = 0, int LeastCrime = 0);
}
