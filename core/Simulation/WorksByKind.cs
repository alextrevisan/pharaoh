namespace Pharaoh.Core.Simulation
{
    /// <summary>The works of each kind of monument, for those who ask one of them for what the others do not have. See <see cref="Monuments"/>.</summary>
    internal sealed record WorksByKind(PyramidWorks Pyramids, Obelisks Obelisks, SunTemples SunTemples, Mausoleums Mausoleums, RoyalTombs Tombs, AbuSimbelWorks AbuSimbel, AlexandrianWorks Alexandria, Sphinxes Sphinxes);
}
