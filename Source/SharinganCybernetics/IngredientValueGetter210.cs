using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // Cell cultivation specifies physical unit counts, including small-volume
    // gold. Keep the native bill and UF printer on the same recipe semantics.
    public sealed class IngredientValueGetter_Unit210 : IngredientValueGetter
    {
        public override float ValuePerUnitOf(ThingDef t) => 1f;
        public override string BillRequirementsDescription(RecipeDef r, IngredientCount ing)
            => ing.GetBaseCount().ToString("0.##") + "x " + ing.filter.Summary;
    }
}
