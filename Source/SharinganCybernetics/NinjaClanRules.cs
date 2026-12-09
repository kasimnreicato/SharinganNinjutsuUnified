using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public sealed class NinjaClanFactionExtension : DefModExtension { public string clan;public bool renegade; }
    public sealed class NinjaClanPawnExtension : DefModExtension { public string clan; public int rank; }
    public sealed class NinjaClanProfile
    {
        public readonly string Id,FactionDef,TraderDef;
        public readonly int Nature;
        public readonly string[] NinjaArts,EliteArts,TraderArts,Scrolls;
        public NinjaClanProfile(string id,int nature,string[] arts,string[] elite,string[] scrolls)
        { Id=id;Nature=nature;FactionDef="SC_"+id+"Faction";TraderDef="SC_"+id+"TraderKind";NinjaArts=arts;EliteArts=elite;TraderArts=new[]{arts[0],"NS_BodyFlicker"};Scrolls=scrolls; }
        public string Label=>DefDatabase<FactionDef>.GetNamedSilentFail(FactionDef)?.LabelCap??Id;
    }
    public static class NinjaClanRules
    {
        private static readonly NinjaClanProfile[] profiles={
            new NinjaClanProfile("Uchiha",0,new[]{"NS_GreatFireball","NS_PhoenixFire","NS_BodyFlicker"},
                new[]{"NS_GreatFireAnnihilation","NS_GroundLightning"},
                new[]{"NS_ScrollGreatFireball","NS_ScrollPhoenixFire","NS_ScrollGreatFireAnnihilation","NS_ScrollFlameBullet","NS_ScrollFireDragonFlame","NS_ScrollGreatFireDestruction","NS_ScrollChidori"}),
            new NinjaClanProfile("Uzumaki",2,new[]{"NS_WindBreakthrough","NS_WaterBullet","NS_BodyFlicker"},
                new[]{"NS_GreatVacuumBullet","NS_WaterCuttingWave"},
                new[]{"NS_ScrollWindBreakthrough","NS_ScrollWaterBullet","NS_ScrollRasengan","NS_ScrollRasenshuriken","NS_ScrollShadowClone","NS_ScrollMultiShadowClone","NS_ScrollEightTrigramsSeal","NS_ScrollFourSymbolsSeal"}),
            new NinjaClanProfile("Senju",3,new[]{"NS_EarthBullet","NS_WaterBullet","NS_MysticalPalm"},
                new[]{"NS_EarthBoulder","NS_WaterCuttingWave"},
                new[]{"NS_ScrollEarthBullet","NS_ScrollWaterBullet","NS_ScrollMysticalPalm","NS_ScrollEarthWall","NS_ScrollWaterWall","NS_ScrollEarthFist","NS_ScrollWaterCuttingWave","NS_ScrollGreatWaterfall","NS_ScrollSageMode"})
,
            new NinjaClanProfile("Hyuga",2,new[]{"NS_BodyFlicker","NS_WindBreakthrough"},new[]{"NS_MysticalPalm"},new[]{"NS_ScrollBodyFlicker","NS_ScrollWindBreakthrough","NS_ScrollMysticalPalm"}),
            new NinjaClanProfile("Kamakura",3,new[]{"NS_EarthBullet","NS_BodyFlicker"},new[]{"NS_EarthBoulder"},new[]{"NS_ScrollBodyFlicker","NS_ScrollEarthWall"}),
            new NinjaClanProfile("Shiomi",1,new[]{"NS_WaterBullet","NS_WaterCuttingWave"},new[]{"NS_GreatWaterfall",HiddenMist.Ability},new[]{"NS_ScrollWaterBullet","NS_ScrollWaterCuttingWave","NS_ScrollWaterWall","NS_ScrollGreatWaterfall",HiddenMist.Scroll}),
            new NinjaClanProfile("Tsubaki",3,new[]{"NS_MysticalPalm","NS_EarthBullet"},new[]{"NS_WaterBullet"},new[]{"NS_ScrollMysticalPalm","NS_ScrollEarthWall","NS_ScrollBodyFlicker"}),
            new NinjaClanProfile("Kazamaki",2,new[]{"NS_WindBreakthrough","NS_BodyFlicker"},new[]{"NS_GreatVacuumBullet"},new[]{"NS_ScrollWindBreakthrough","NS_ScrollRasenshuriken","NS_ScrollBodyFlicker"}),
            new NinjaClanProfile("Toishi",0,new[]{"NS_FlameBullet","NS_BodyFlicker"},new[]{"NS_PhoenixFire"},new[]{"NS_ScrollFlameBullet","NS_ScrollBodyFlicker"})
        };
        public static IReadOnlyList<NinjaClanProfile> All=>profiles;
        public static readonly string[] CommonScrolls={"NS_ScrollWaterWalking","NS_ScrollTransformation","NS_ScrollBodyFlicker","NS_ScrollPuppet"};
        public static NinjaClanProfile ForDef(string name)
        {
            var match=profiles.FirstOrDefault(p=>p.FactionDef==name||p.Id==name);
            if(match!=null||string.IsNullOrEmpty(name))return match;
            string clan=DefDatabase<FactionDef>.GetNamedSilentFail(name)?.GetModExtension<NinjaClanFactionExtension>()?.clan;
            return profiles.FirstOrDefault(p=>p.Id==clan);
        }
        public static NinjaClanProfile ForFaction(Faction faction)=>ForDef(faction?.def?.defName);
        public static bool IsClanFaction(Faction faction)=>ForFaction(faction)!=null;
        public static NinjaClanProfile ForPawn(Pawn pawn)
        {
            var marker=NinjaClanPawns.Training(pawn);
            return ForDef(marker?.factionDef)??ForDef(marker?.clan)??ForDef(pawn?.kindDef?.GetModExtension<NinjaClanPawnExtension>()?.clan)??ForFaction(pawn?.Faction);
        }
        public static bool IsClanTrader(Pawn pawn)=>pawn?.trader!=null&&ForFaction(pawn.Faction)!=null;
        public static bool IsScroll(NinjaClanProfile clan,ThingDef def)=>clan!=null&&def!=null&&
            ClanScrollCatalog195.Scrolls(clan).Contains(def);
        public static bool IsMerchandise(NinjaClanProfile clan,ThingDef def)=>IsScroll(clan,def)||clan!=null&&NinjaMerchandise.ForClan(clan.Id).Contains(def?.defName)||clan!=null&&def?.defName=="NS_SummoningBook";
        public static int Price(Thing thing)=>thing==null?0:Math.Max(1,(int)Math.Ceiling(NinjaNativeTrade.BuyPrice(thing,thing.MarketValue)));
    }
}
