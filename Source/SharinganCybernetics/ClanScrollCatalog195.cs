using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SharinganCybernetics
{
    [StaticConstructorOnStartup]
    public static class ClanScrollCatalog195
    {
        static readonly Dictionary<string,string[]> Extra=new Dictionary<string,string[]>
        {
            {"Uchiha",new[]{"NS_ScrollFireAnnihilationStrike","NS_ScrollFireDragonClaw","NS_ScrollRaikiri","NS_ScrollFourPillarBind","NS_ScrollFalseDarkness","NS_ScrollLightningFangs","NS_ScrollKirin","NS_ScrollLightningPulse","NS_ScrollGroundLightning"}},
            {"Uzumaki",new[]{"NS_ScrollFlyingRaijin","NS_ScrollReaperDeathSeal","NS_ScrollReaperDeathSealRelease","NS_ScrollTailedBeastRelease","NS_ScrollFiveElementsSeal","NS_ScrollContractSeal"}},
            {"Senju",new[]{"NS_ScrollSwamp","NS_ScrollEarthFlowSurge","NS_ScrollEarthPrisonArt","NS_ScrollEarthBoulder","NS_ScrollEdoTensei"}},
            {"Shiomi",new[]{"NS_ScrollWaterShockwave","NS_ScrollWaterVortex","NS_ScrollWaterWildWave","NS_ScrollWaterPrisonArt","NS_ScrollWaterClone"}},
            {"Kazamaki",new[]{"NS_ScrollWindHandBlade","NS_ScrollWindBlades","NS_ScrollVacuumBullets","NS_ScrollGreatVacuumBullet"}},
            {"Kamakura",new[]{"NS_ScrollEightGates"}},
            {"Toishi",new[]{"NS_ScrollLightningChakraMode"}}
        };
        static readonly Dictionary<string,List<ThingDef>> Cache=new Dictionary<string,List<ThingDef>>();
        static readonly System.Reflection.FieldInfo SingleField=AccessTools.Field(typeof(StockGenerator_SingleDef),"thingDef");
        private static readonly HashSet<ThingDef> WoodScrolls = new HashSet<ThingDef>(
            DefDatabase<ThingDef>.AllDefsListForReading.Where(IsWoodScroll));

        public static ThingDef SingleDef(StockGenerator_SingleDef generator)=>SingleField!=null?SingleField.GetValue(generator) as ThingDef:DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(generator.HandlesThingDef);

        private static bool IsWoodScroll(ThingDef def)
        {
            if (!TradeabilityUtility.TraderCanSell(def.tradeability)) return false;
            var lessons = def.GetCompProperties<CompProperties_Book>()?.doers;
            return lessons?.OfType<BookOutcomeProperties_LearnNinjutsu>().Any(lesson =>
                !string.IsNullOrEmpty(lesson.abilityDef) && Mokuton.Art(lesson.abilityDef) is WoodArtDef art &&
                art.art != WoodArt.BuddhaAssault && DefDatabase<AbilityDef>.GetNamedSilentFail(lesson.abilityDef) != null) == true;
        }

        internal static bool IsWoodReleaseScroll(ThingDef def) => WoodScrolls.Contains(def);

        internal static IEnumerable<Thing> GenerateWoodStock(IntRange count, Faction faction)
        {
            if (WoodScrolls.Count == 0) yield break;
            foreach (ThingDef def in WoodScrolls.OrderBy(def => def.defName, StringComparer.Ordinal)
                .InRandomOrder().Take(count.RandomInRange))
                foreach (Thing item in StockGeneratorUtility.TryMakeForStock(def, 1, faction))
                    yield return item;
        }

        static ClanScrollCatalog195()
        {
            // Consolidate only our clan scroll generators. Other merchandise and vanilla traders stay intact.
            foreach(var trader in DefDatabase<TraderKindDef>.AllDefsListForReading)
            {
                var profile=NinjaClanRules.ForDef(trader.faction?.defName);
                if (profile == null)
                {
                    if (WoodScrolls.Count > 0 && (trader.defName == "Caravan_Outlander_Exotic" ||
                        trader.defName == "Orbital_Exotic"))
                    {
                        trader.stockGenerators ??= new List<StockGenerator>();
                        if (!trader.stockGenerators.Any(generator => generator is StockGenerator_WoodReleaseScrolls))
                            trader.stockGenerators.Add(new StockGenerator_WoodReleaseScrolls());
                    }
                    continue;
                }
                trader.stockGenerators??=new List<StockGenerator>();
                trader.stockGenerators.RemoveAll(g=>g is StockGenerator_ClanScrolls195||g is StockGenerator_SingleDef s&&SingleDef(s)?.defName.StartsWith("NS_Scroll",StringComparison.Ordinal)==true);
                trader.stockGenerators.Add(new StockGenerator_ClanScrolls195{clan=profile.Id});
            }
        }
        public static IReadOnlyList<ThingDef> Scrolls(NinjaClanProfile profile)
        {
            if(profile==null)return Array.Empty<ThingDef>();
            if(!Cache.TryGetValue(profile.Id,out var result))
            {
                var extra=Extra.TryGetValue(profile.Id,out var names)?names:Array.Empty<string>();
                result=NinjaClanRules.CommonScrolls.Concat(profile.Scrolls).Concat(extra).Distinct()
                    .Select(n=>DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(d=>d!=null&&TradeabilityUtility.TraderCanSell(d.tradeability))
                    .Concat(profile.Id == "Senju" ? WoodScrolls.AsEnumerable() : Enumerable.Empty<ThingDef>())
                    .Distinct().OrderBy(d=>d.label).ToList();
                Cache[profile.Id]=result;
            }
            return result;
        }
        public static IEnumerable<string> Sources(ThingDef def)
        {
            foreach (var clan in NinjaClanRules.All)
                if (Scrolls(clan).Contains(def))
                    yield return clan.Label;
            if (!IsWoodReleaseScroll(def)) yield break;
            foreach (string id in new[] { "Caravan_Outlander_Exotic", "Orbital_Exotic" })
            {
                var trader = DefDatabase<TraderKindDef>.GetNamedSilentFail(id);
                if (trader?.stockGenerators?.Any(generator => generator is StockGenerator_WoodReleaseScrolls) == true)
                    yield return trader.LabelCap;
            }
        }
    }
    public sealed class StockGenerator_ClanScrolls195:StockGenerator
    {
        public string clan;
        public override bool HandlesThingDef(ThingDef def)=>ClanScrollCatalog195.Scrolls(NinjaClanRules.ForDef(clan)).Contains(def);
        public override IEnumerable<Thing> GenerateThings(PlanetTile tile,Faction faction=null)
        {
            foreach(var def in ClanScrollCatalog195.Scrolls(NinjaClanRules.ForDef(clan)))
                if (!ClanScrollCatalog195.IsWoodReleaseScroll(def) && Rand.Chance(.5f))
                    foreach (var item in StockGeneratorUtility.TryMakeForStock(def, 1, faction))
                        yield return item;
            if (clan == "Senju")
                foreach (var item in ClanScrollCatalog195.GenerateWoodStock(new IntRange(4, 6), faction))
                    yield return item;
        }
    }

    public sealed class StockGenerator_WoodReleaseScrolls : StockGenerator
    {
        public override bool HandlesThingDef(ThingDef def) => ClanScrollCatalog195.IsWoodReleaseScroll(def);

        public override IEnumerable<Thing> GenerateThings(PlanetTile tile, Faction faction = null) =>
            ClanScrollCatalog195.GenerateWoodStock(new IntRange(1, 2), faction);
    }
}
