using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjaWardrobe197
    {
        static object Extension(Def def,string name)=>def?.modExtensions?.FirstOrDefault(e=>e.GetType().Name==name);
        public static string Clan(Pawn pawn)
        {
            var marker=Extension(pawn?.kindDef,"NinjaClanPawnExtension");
            return marker==null?null:AccessTools.Field(marker.GetType(),"clan")?.GetValue(marker) as string;
        }
        public static bool Eligible(Pawn pawn)=>pawn?.RaceProps?.Humanlike==true&&pawn.Faction!=null&&!pawn.Faction.IsPlayer&&
            pawn.apparel!=null&&!pawn.Spawned&&!pawn.Dead&&!pawn.IsPrisoner&&!CloneTacticsPolicy.IsClone(pawn)&&Clan(pawn)!=null;
        public static int Roll(int identity)
        {
            unchecked{uint n=(uint)identity^0x197D65A1u;n^=n>>16;n*=0x7FEB352Du;n^=n>>15;n*=0x846CA68Bu;n^=n>>16;return (int)(n%100);}
        }
        public static bool Rogue(Pawn pawn)
        {
            var faction=Extension(pawn?.Faction?.def,"NinjaClanFactionExtension");
            if(faction!=null)return AccessTools.Field(faction.GetType(),"renegade")?.GetValue(faction) is bool yes&&yes;
            var player=Find.FactionManager?.AllFactionsListForReading.FirstOrDefault(f=>f.IsPlayer);
            return player!=null&&pawn?.Faction?.HostileTo(player)==true;
        }
        public static bool FireCloud(Pawn pawn)=>Rogue(pawn)&&Roll(pawn.thingIDNumber)<5;
        public static string Uniform(Pawn pawn)
        {
            string clan=Clan(pawn);bool elite=pawn.kindDef.defName.EndsWith("Elite",StringComparison.Ordinal);
            if(pawn.kindDef.trader)return "NS_CasualWear";
            if(clan=="Tsubaki")return "NS_MedicWear";
            if(elite)return "NS_AnbuWear";
            if(clan=="Kazamaki"||clan=="Shiomi")return "NS_ScoutWear";
            if(clan=="Kamakura")return "NS_WeightedWear";
            return Roll(pawn.thingIDNumber)%2==0?"NS_TrainingWear":"NS_ScoutWear";
        }
        public static void Apply(Pawn pawn)
        {
            if(!Eligible(pawn))return;
            var quality=pawn.kindDef.defName.EndsWith("Elite",StringComparison.Ordinal)?QualityCategory.Good:QualityCategory.Normal;
            Wear(pawn,FireCloud(pawn)?"NS_RogueRobe":pawn.kindDef.trader?"NS_ClanRobe":Uniform(pawn),quality);
            Wear(pawn,"NS_NinjaHeadband",quality);
        }
        public static bool OutfitRaider(Pawn pawn,bool elite=false)
        {
            if(pawn?.apparel==null||pawn.Dead||pawn.Downed||pawn.IsPrisoner||pawn.Faction?.IsPlayer!=false||CloneTacticsPolicy.IsClone(pawn))return false;
            if(pawn.apparel.WornApparel.Any(a=>EverydayRules199.BodyClothing(a.def)))return true;
            var quality=elite?QualityCategory.Good:QualityCategory.Normal;
            Wear(pawn,Roll(pawn.thingIDNumber)<5?"NS_RogueRobe":elite?"NS_AnbuWear":"NS_ScoutWear",quality);Wear(pawn,"NS_NinjaHeadband",quality);
            return pawn.apparel.WornApparel.Any(a=>EverydayRules199.BodyClothing(a.def));
        }
        static bool Wear(Pawn pawn,string id,QualityCategory quality)
        {
            var def=EverydayFit198.ForPawn(pawn,id);
            if(def==null||!ApparelUtility.HasPartsToWear(pawn,def)||pawn.apparel.WornApparel.Any(a=>a.def==def))return false;
            var conflicts=pawn.apparel.WornApparel.Where(a=>!ApparelUtility.CanWearTogether(a.def,def,pawn.RaceProps.body)).ToList();
            // Keep required quest garments and high-tech armour, rather than
            // reducing a generated pawn's protection just to change its look.
            if(conflicts.Any(a=>!a.def.destroyable||pawn.kindDef.apparelRequired?.Contains(a.def)==true||a.def.techLevel>=TechLevel.Spacer))return false;
            var item=(Apparel)ThingMaker.MakeThing(def,def.MadeFromStuff?ThingDefOf.Cloth:null);
            if(!item.PawnCanWear(pawn)){item.Destroy(DestroyMode.Vanish);return false;}
            item.TryGetComp<CompQuality>()?.SetQuality(quality,ArtGenerationContext.Outsider);
            foreach(var old in conflicts){pawn.apparel.Remove(old);old.Destroy(DestroyMode.Vanish);}
            pawn.apparel.Wear(item,false);
            if(item.Wearer==pawn)return true;
            if(!item.Destroyed)item.Destroy(DestroyMode.Vanish);return false;
        }
    }
}
