using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Garment-space adjustments only. Never change a race, body type, head,
    // mesh pool, HAR draw-size setting or any hair/ear rendering rule.
    public static class EverydayFit198
    {
        public static string VariantName(string race,string original)
        {
            string prefix=race=="Kiiro_Race"?"Kiiro":race=="Wolfein_Race"?"Wolfein":race;
            return "NS_"+prefix+"_"+original.Substring(3);
        }
        public static ThingDef ForPawn(Pawn pawn,string original)=>DefDatabase<ThingDef>.GetNamedSilentFail(VariantName(pawn.def.defName,original))??DefDatabase<ThingDef>.GetNamedSilentFail(original);
        public static bool Profile(string race,out Vector2 body,out Vector2 vest,out Vector2 shell,out float down,out float vestDown)
        {
            body=vest=shell=Vector2.one;down=vestDown=0;
            switch(race)
            {
                case "Kiiro_Race": body=new Vector2(.53f,.73f);vest=new Vector2(.53f,.47f);shell=new Vector2(.65f,.78f);down=.14f;vestDown=.02f;return true;
                case "Axolotl": body=new Vector2(.43f,.69f);vest=new Vector2(.43f,.42f);shell=new Vector2(.53f,.75f);down=.16f;vestDown=.045f;return true;
                case "Wolfein_Race": body=new Vector2(.61f,.79f);vest=new Vector2(.61f,.45f);shell=new Vector2(.75f,.86f);down=.11f;vestDown=-.04f;return true;
                case "Ratkin": body=new Vector2(.52f,.66f);vest=new Vector2(.52f,.44f);shell=new Vector2(.64f,.73f);down=.07f;vestDown=-.035f;return true;
                default:return false;
            }
        }
        static EverydayGearExtension192 Fit(PawnRenderNode node)=>node?.apparel?.def.GetModExtension<EverydayGearExtension192>();
        public static Vector2 Scale(PawnRenderNode node,PawnDrawParms parms)
        {
            if(ApparelContour199.Applies(node))return Vector2.one;
            var fit=Fit(node);
            if(fit==null||!Profile(fit.fitRace,out var body,out var vest,out var shell,out _,out _))return Vector2.one;
            string id=fit.baseApparel;
            if(id=="NS_NinjaHeadband")
            {
                bool side=parms.facing==Rot4.East||parms.facing==Rot4.West;
                return new Vector2(fit.fitRace=="Ratkin"?(side?.94f:.96f):(side?.80f:.88f),1f);
            }
            if(node.apparel.def.apparel.LastLayer==ApparelLayerDefOf.Overhead||node.apparel.RenderAsPack())return Vector2.one;
            if(id=="NS_TacticalVest")return vest;
            return node.apparel.def.apparel.layers.Contains(ApparelLayerDefOf.Shell)?shell:body;
        }
        public static Vector3 Offset(PawnRenderNode node,PawnDrawParms parms)
        {
            if(ApparelContour199.Applies(node))return Vector3.zero;
            var fit=Fit(node);
            if(fit==null||!Profile(fit.fitRace,out _,out _,out _,out float down,out float vestDown))return Vector3.zero;
            string id=fit.baseApparel;
            if(id=="NS_NinjaHeadband")
            {
                float back=fit.fitRace=="Ratkin"?0f:.06f;
                return parms.facing==Rot4.East?new Vector3(-back,0,0):parms.facing==Rot4.West?new Vector3(back,0,0):Vector3.zero;
            }
            if(node.apparel.def.apparel.LastLayer==ApparelLayerDefOf.Overhead||node.apparel.RenderAsPack())return Vector3.zero;
            return new Vector3(0,0,id=="NS_TacticalVest"?-vestDown:node.apparel.def.apparel.layers.Contains(ApparelLayerDefOf.Shell)?-down-.03f:-down);
        }
    }
    [HarmonyPatch(typeof(Apparel),nameof(Apparel.PawnCanWear))]
    public static class EverydayRaceApparel198
    {
        static void Postfix(Apparel __instance,[HarmonyArgument(0)] Pawn pawn,ref bool __result)
        {string race=__instance.def.GetModExtension<EverydayGearExtension192>()?.fitRace;if(!string.IsNullOrEmpty(race)&&pawn?.def.defName!=race)__result=false;}
    }
    [HarmonyPatch(typeof(PawnRenderNodeWorker),nameof(PawnRenderNodeWorker.ScaleFor))]
    public static class EverydayGarmentScale198
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(PawnRenderNode node,PawnDrawParms parms,ref Vector3 __result)
        {var s=EverydayFit198.Scale(node,parms);__result.x*=s.x;__result.z*=s.y;}
    }
    [HarmonyPatch(typeof(PawnRenderNodeWorker),nameof(PawnRenderNodeWorker.OffsetFor))]
    public static class EverydayGarmentOffset198
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(PawnRenderNode node,PawnDrawParms parms,ref Vector3 __result)
        {__result+=EverydayFit198.Offset(node,parms)+SpriteOffsets.At(node?.apparel?.def,parms.facing);}
    }
}
