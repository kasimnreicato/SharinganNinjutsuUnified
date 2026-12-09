using Verse;

namespace NinjutsuSystem
{
    // Compatibility type for maps which serialized the original component.
    public sealed class MapComponent_WoodPalms : MapComponent
    {
        public MapComponent_WoodPalms(Map map) : base(map) { }
        public void Add(CompWoodConstruct source) => WoodCombatPresentation.Palms(source);
    }
}
