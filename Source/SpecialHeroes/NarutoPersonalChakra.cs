using HarmonyLib;
using NinjutsuSystem;
using Verse;

namespace NinjaSpecialHeroes
{
    public static class NarutoPersonalChakra
    {
        // The permanent hero owns this passive, independently of gene, faction,
        // training points and the private tailed-beast reservoir. Temporary
        // clones are ordinary Pawns and deliberately do not receive it.
        public static NarutoOriginalProfile Profile(Pawn pawn)=>(pawn as Pawn_NarutoOriginal)?.heroDef?.original;
        public static void EnsureMarker(Pawn_NarutoOriginal pawn)
        {
            if(pawn?.initialized!=true||pawn.health?.hediffSet==null||pawn.Destroyed)return;
            var def=DefDatabase<HediffDef>.GetNamedSilentFail("NH_NarutoChakraConstitution");
            if(def!=null&&!pawn.health.hediffSet.HasHediff(def))pawn.health.AddHediff(def);
        }
    }
    public sealed class HediffCompProperties_NarutoChakra : HediffCompProperties
    {public HediffCompProperties_NarutoChakra(){compClass=typeof(HediffComp_NarutoChakra);}}
    public sealed class HediffComp_NarutoChakra : HediffComp
    {
        public override string CompTipStringExtra
        {
            get
            {
                var p=NarutoPersonalChakra.Profile(parent.pawn);
                return p==null?null:"自身查克拉容量 +"+p.personalChakraBonus.ToString("0")+"\n自身查克拉恢复 ×"+p.personalRecoveryFactor.ToString("0.##")+
                    "\n独立于八维修炼和九尾封印的专属体质。";
            }
        }
    }
    [HarmonyPatch(typeof(HediffComp_Chakra),nameof(HediffComp_Chakra.Maximum),MethodType.Getter)]
    internal static class NarutoPersonalChakraCapacity
    {
        private static void Postfix(HediffComp_Chakra __instance,ref float __result)
        {
            var pawn=__instance.parent?.pawn;var p=NarutoPersonalChakra.Profile(pawn);
            // Use the same final capacity penalty as the native personal pool.
            if(p!=null)__result+=p.personalChakraBonus*NinjaRules214.CapacityFactor(pawn);
        }
    }
    [HarmonyPatch(typeof(HediffComp_Chakra),nameof(HediffComp_Chakra.RecoveryPerDay),MethodType.Getter)]
    internal static class NarutoPersonalChakraRecovery
    {
        private static void Postfix(HediffComp_Chakra __instance,ref float __result)
        {
            var p=NarutoPersonalChakra.Profile(__instance.parent?.pawn);
            if(p!=null)__result*=p.personalRecoveryFactor;
        }
    }
}
