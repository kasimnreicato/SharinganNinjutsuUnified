using HarmonyLib;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(PawnRenderNodeWorker),nameof(PawnRenderNodeWorker.GetMaterialPropertyBlock))]
    internal static class BeastCloakTint
    {
        internal static bool Active(Pawn pawn)=>pawn?.Spawned==true&&!pawn.Dead&&
            BeastCloakAppearance.State(pawn) is BeastBondState b&&!b.transformed&&(b.mode!=BeastChakraMode.Off||b.Transitioning);
        internal static void Apply(MaterialPropertyBlock block,PawnDrawParms parms)
        {
            // Never bake a transient glow into portraits or the reusable pawn atlas.
            if(block==null||parms.Portrait||parms.Cache||parms.Statue||!Active(parms.pawn))return;
            var b=BeastCloakAppearance.State(parms.pawn);
            float glow=BeastTransitionGeometry.Glow(b.mode,b.transformed,b.Transitioning,b.TransitionProgress);
            Color old=block.GetColor(ShaderPropertyIDs.Color);
            if(old.a<=0.001f&&parms.tint.a>0.001f)old=parms.tint;
            block.SetColor(ShaderPropertyIDs.Color,BeastTransitionGeometry.CloakColor(old,glow));
        }
        private static void Postfix(MaterialPropertyBlock __result,PawnRenderNode node,Material material,PawnDrawParms parms)
        {Apply(__result,parms);BeastApparelGold.Apply(__result,node,material,parms);}
    }
    [HarmonyPatch(typeof(PawnRenderNodeWorker),nameof(PawnRenderNodeWorker.PreDraw))]
    internal static class BeastCloakPreDrawTint
    {private static void Postfix(PawnRenderNode node,PawnDrawParms parms)=>BeastCloakTint.Apply(node.MatPropBlock,parms);}
    [HarmonyPatch(typeof(PawnRenderer),"ParallelGetPreRenderResults")]
    internal static class BeastCloakDirectRender
    {
        // Only glowing human hosts need direct drawing so tint changes smoothly at
        // distant zoom, without invalidating everyone's cached graphics every tick.
        private static void Prefix(Pawn ___pawn,ref bool disableCache)
        {if(BeastCloakTint.Active(___pawn))disableCache=true;}
    }
}
