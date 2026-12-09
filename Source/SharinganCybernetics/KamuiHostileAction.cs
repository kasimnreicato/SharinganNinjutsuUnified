using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace SharinganCybernetics
{
    internal readonly struct KamuiHostileAction
    {
        private const int GoodwillLoss = 75;
        private readonly Faction owner;
        private readonly int goodwillBefore;
        private readonly GlobalTargetInfo origin;

        private KamuiHostileAction(Faction owner, Pawn target)
        {
            this.owner = owner;
            goodwillBefore = Faction.OfPlayer.GoodwillWith(owner);
            origin = new GlobalTargetInfo(target.Position, target.Map);
        }

        internal bool HasOwner => owner != null;

        internal static KamuiHostileAction Capture(Pawn caster, Thing thing)
        {
            if (caster?.Spawned != true || caster.Faction != Faction.OfPlayer ||
                KamuiDimensionUtility.IsDimension(caster.Map) || thing == caster ||
                !(thing is Pawn target) || !target.Spawned || target.Map != caster.Map || target.Dead ||
                target.Faction == caster.Faction || target.IsSlaveOfColony)
                return default;

            Faction owner = target.HomeFaction ?? target.Faction ?? target.GetLord()?.faction;
            return owner == null || owner == caster.Faction || owner.HostileTo(caster.Faction)
                ? default : new KamuiHostileAction(owner, target);
        }

        internal void ReportIfUncharged()
        {
            if (owner == null || owner.HostileTo(Faction.OfPlayer) ||
                Faction.OfPlayer.GoodwillWith(owner) < goodwillBefore)
                return;

            Faction.OfPlayer.TryAffectGoodwillWith(owner, -GoodwillLoss, true, true,
                HistoryEventDefOf.UsedHarmfulAbility, origin);
        }
    }
}
