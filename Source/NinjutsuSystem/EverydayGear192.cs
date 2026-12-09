using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class EverydayGearExtension192 : DefModExtension { public string baseApparel;public string fitRace; }
    public static class EverydayGear192
    {
        private static string[] goods;
        public static string[] Goods => goods??(goods=DefDatabase<ThingDef>.AllDefsListForReading.Where(Own).Select(d=>d.defName).ToArray());
        public static bool Own(ThingDef d) => d?.GetModExtension<EverydayGearExtension192>() != null;
        public static bool Wearing(Pawn p,string id) => p?.apparel?.WornApparel.Any(a=>a.def.defName==id||a.def.GetModExtension<EverydayGearExtension192>()?.baseApparel==id)==true;
        public static float Training(Pawn p) => Wearing(p,"NS_TrainingWear") ? 1.15f : 1f;
        public static float Weights(Pawn p,int direction) => direction!=1&&Wearing(p,"NS_WeightedWear") ? 1.35f : 1f;
        public static float Ramune(Pawn p)
        {
            // A drink cannot grant chakra to a non-ninja or bypass the no-chakra trait.
            if(ChakraAffinityUtility.Get(p)?.HasNoChakra==true)return 0;
            var c=ChakraUtility.Comp(p);if(c==null)return 0;
            var def=DefDatabase<HediffDef>.GetNamed("NS_RamuneCooldown");
            if(p.health.hediffSet.HasHediff(def))return 0;
            float before=c.chakra;c.chakra=Mathf.Min(c.Maximum,c.chakra+c.Maximum*.10f);
            p.health.AddHediff(def);return c.chakra-before;
        }
        public static IEnumerable<DeckEntry163> InventoryEntries(Pawn p)
        {
            foreach(var g in NinjaInventoryTools.Held(p).Where(t=>!t.Destroyed&&Own(t.def)&&t.def.ingestible!=null).GroupBy(t=>t.def))
            {
                Thing food=g.First();var command=new DeckAction163{defaultLabel=food.def.LabelCap,
                    defaultDesc=food.def.description,icon=food.def.uiIcon,countLabel=g.Sum(t=>t.stackCount).ToString(),
                    action=()=>{
                        if(!p.Spawned||p.Downed||p.InMentalState||food.Destroyed||!food.IngestibleNow||food.holdingOwner!=p.inventory?.innerContainer)return;
                        var job=JobMaker.MakeJob(JobDefOf.Ingest,food);job.count=1;p.jobs.TryTakeOrderedJob(job);
                    }};
                if(!p.Spawned||p.Downed||p.InMentalState||!food.IngestibleNow)command.Disable(NinjaCommandDeck163.T("Unavailable"));
                yield return new DeckEntry163{key="daily192:"+food.def.defName,category="Tools",command=command,item=food,count=g.Sum(t=>t.stackCount)};
            }
        }
        // Only whitelist this mod's new garments; leave every other race restriction untouched.
        public static int AllowHarApparel()
        {
            var fieldType=AccessTools.TypeByName("AlienRace.ThingDef_AlienRace");if(fieldType==null)return 0;
            var own=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>Own(d)&&d.IsApparel).ToArray();int changed=0;
            var restricted=AccessTools.Field(AccessTools.TypeByName("AlienRace.RaceRestrictionSettings"),"apparelRestricted")?.GetValue(null) as HashSet<ThingDef>;
            foreach(var d in own)if(!string.IsNullOrEmpty(d.GetModExtension<EverydayGearExtension192>()?.fitRace))restricted?.Add(d);
            foreach(var race in DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.race?.Humanlike==true&&fieldType.IsInstanceOfType(d)))
            {
                object settings=AccessTools.Field(fieldType,"alienRace")?.GetValue(race);
                object restriction=settings==null?null:AccessTools.Field(settings.GetType(),"raceRestriction")?.GetValue(settings);
                var white=restriction==null?null:AccessTools.Field(restriction.GetType(),"whiteApparelList")?.GetValue(restriction) as IList;
                if(white==null)continue;
                foreach(var d in own)if((string.IsNullOrEmpty(d.GetModExtension<EverydayGearExtension192>()?.fitRace)||d.GetModExtension<EverydayGearExtension192>().fitRace==race.defName)&&!white.Contains(d)){white.Add(d);changed++;}
            }
            return changed;
        }
    }
    [StaticConstructorOnStartup]
    public static class EverydayGearSetup192
    {
        static EverydayGearSetup192(){EverydayGear192.AllowHarApparel();}
    }
    public sealed class IngestionOutcomeDoer_Ramune192 : IngestionOutcomeDoer
    {
        protected override void DoIngestionOutcomeSpecial(Pawn pawn,Thing ingested,int ingestedCount)
        {if(ingestedCount>0&&pawn?.health!=null)EverydayGear192.Ramune(pawn);}
    }
    [HarmonyPatch(typeof(NinjaCommandDeck163),nameof(NinjaCommandDeck163.Entries))]
    public static class EverydayInventory192
    {
        static void Postfix(Pawn p,List<DeckEntry163> __result){if(p!=null)__result.AddRange(EverydayGear192.InventoryEntries(p));}
    }
    [HarmonyPatch(typeof(NinjaResearch156),nameof(NinjaResearch156.TrainingSpeed))]
    public static class EverydayTraining192
    {static void Postfix(Pawn p,ref float __result){__result*=EverydayGear192.Training(p);}}
    [HarmonyPatch(typeof(MentorTraining175),nameof(MentorTraining175.FoodFactor))]
    public static class EverydayWeightsFood192
    {static void Postfix(Pawn p,ref float __result){if(__result>1f&&EverydayGear192.Wearing(p,"NS_WeightedWear"))__result*=1.2f;}}
    // HAR races with custom BodyTypeDefs retain HAR's own positioning and mesh scaling.
    // Only the texture suffix falls back to our slim garment when no standard body type is used.
    [HarmonyPatch(typeof(ApparelGraphicRecordGetter),nameof(ApparelGraphicRecordGetter.TryGetGraphicApparel))]
    public static class EverydayBodyFallback192
    {
        static void Prefix(Apparel apparel,ref BodyTypeDef bodyType)
        {
            if(!EverydayGear192.Own(apparel?.def)||bodyType==null)return;
            if(!new[]{"Male","Female","Thin","Fat","Hulk","Child","Baby"}.Contains(bodyType.defName))bodyType=BodyTypeDefOf.Thin;
        }
    }
    [HarmonyPatch(typeof(PawnGenerator),nameof(PawnGenerator.GeneratePawn),new[]{typeof(PawnGenerationRequest)})]
    public static class EverydayEliteRobe192
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(Pawn __result,PawnGenerationRequest request)
        {if(!request.ForceNoGear)NinjaWardrobe197.Apply(__result);}
    }
}
