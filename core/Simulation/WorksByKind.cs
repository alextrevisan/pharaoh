using System.Collections.Generic;

namespace Pharaoh.Core.Simulation
{
    /// <summary>The works of each kind of monument, for those who ask one of them for what the others do not have. See <see cref="Monuments"/>.</summary>
    internal sealed record WorksByKind(PyramidWorks Pyramids, Obelisks Obelisks, SunTemples SunTemples, Mausoleums Mausoleums, RoyalTombs Tombs, AbuSimbelWorks AbuSimbel, AlexandrianWorks Alexandria, Sphinxes Sphinxes)
    {
        public static WorksByKind Of(CityScene scene, Walking walking, Storage storage, Sleds sleds) =>
            new(new PyramidWorks(scene, walking, sleds), new Obelisks(scene, walking, storage), new SunTemples(scene, walking, storage, sleds), new Mausoleums(scene, walking, storage, sleds),
                new RoyalTombs(scene, walking, sleds), new AbuSimbelWorks(scene, walking, sleds), new AlexandrianWorks(scene, walking, sleds), new Sphinxes(scene, walking));

        /// <summary>In the order that people look for something to do, after the pyramids.</summary>
        public IReadOnlyList<IMonumentWorks> Others => [Obelisks, SunTemples, Mausoleums, Tombs, AbuSimbel, Alexandria, Sphinxes];
    }
}
