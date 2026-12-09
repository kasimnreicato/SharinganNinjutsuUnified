using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class NinjutsuCastLevelRecord : IExposable
    {
        public Pawn pawn;
        public string ability;
        public int level = 5;
        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref ability, "ability");
            Scribe_Values.Look(ref level, "level", 5);
        }
    }

    public sealed class GameComponent_NinjutsuCastLevels : GameComponent
    {
        private List<NinjutsuCastLevelRecord> records = new List<NinjutsuCastLevelRecord>();
        private List<NinjutsuChargedSnapshot> charged = new List<NinjutsuChargedSnapshot>();
        public GameComponent_NinjutsuCastLevels(Game game) { }
        public void StoreCharge(Pawn pawn,string id)
        {
            charged.RemoveAll(r=>r.pawn==pawn && (r.ability=="NS_Rasengan" || r.ability=="NS_OdamaRasengan"));
            charged.Add(new NinjutsuChargedSnapshot {pawn=pawn,ability=id,snapshot=BeastNinjutsuBoost.Capture(pawn,id)});
        }
        public NinjutsuCastSnapshot Charge(Pawn pawn,string id) => charged.FirstOrDefault(r=>r.pawn==pawn&&r.ability==id)?.snapshot;
        public void ClearCharge(Pawn pawn) => charged.RemoveAll(r=>r.pawn==pawn);
        public int Level(Pawn pawn, string ability) => records.FirstOrDefault(r => r.pawn == pawn && r.ability == ability)?.level ?? 5;
        public void Set(Pawn pawn, string ability, int level)
        {
            var record = records.FirstOrDefault(r => r.pawn == pawn && r.ability == ability);
            if (record == null) { record = new NinjutsuCastLevelRecord { pawn = pawn, ability = ability }; records.Add(record); }
            record.level = Mathf.Clamp(level, 1, 5);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref records, "ninjutsuCastLevels", LookMode.Deep);
            Scribe_Collections.Look(ref charged,"ninjutsuChargedSnapshots",LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (records == null) records = new List<NinjutsuCastLevelRecord>();
                records.RemoveAll(r => r?.pawn == null || r.ability == null);
                if(charged==null)charged=new List<NinjutsuChargedSnapshot>();
                charged.RemoveAll(r=>r?.pawn==null||r.ability==null);
            }
        }
    }

    public static class NinjutsuCastLevel
    {
        public static bool Applies(string id) => NinjutsuGrowth.Attack(id) || id == "NS_BodyFlicker";
        public static int BaseLevel(Pawn pawn, string id) => Mathf.Min(
            Applies(id) ? (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game))?.Level(pawn, id) ?? 5 : 5,
            Mathf.Min(NinjutsuGrowth.Stage(MasteryUtility.Value(pawn, id)) + 1,EdoBodyRules.MaximumLevel(pawn,id)));
        public static int Level(Pawn pawn, string id) => BeastNinjutsuBoost.Current(pawn,id)?.level ??
            BaseLevel(pawn,id)+BeastNinjutsuBoost.Bonus(pawn,id);
        public static float Mastery(Pawn pawn, string id) => (Level(pawn, id) - 1) / 4f;
        // Lower tiers also restrain capacity-driven expansion; damage still uses actual capacity.
        public static float Capacity(Pawn pawn, string id) => CapacityForLevel(NinjutsuGrowth.Capacity(pawn), Level(pawn, id));
        public static float CapacityForLevel(float actual, int level) => level >= 5 ? actual : Mathf.Min(actual, (Mathf.Clamp(level, 1, 5) - 1) / 4f);
        public static bool Restricted(Pawn pawn, string id) =>
            BeastNinjutsuBoost.Bonus(pawn,id)>0 || EdoBodyRules.MaximumLevel(pawn,id)<5 ||
            ((global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game))?.Level(pawn, id) ?? 5) < 5;
        public static void Open(Ability origin, Action beginTargeting,bool singleActor=false)
        {Find.WindowStack.Add(new FloatMenu(Options(origin,beginTargeting,singleActor)));}
        public static List<FloatMenuOption> Options(Ability origin,Action afterChoice,bool singleActor=false)
        {
            var members = singleActor?new List<Ability>{origin}:NinjutsuGroupCastUtility.SelectedAbilities(origin);
            int maximum = members.Select(a => Mathf.Min(NinjutsuGrowth.Stage(MasteryUtility.Value(a.pawn, a.def.defName)) + 1,EdoBodyRules.MaximumLevel(a.pawn,a.def.defName))).DefaultIfEmpty(1).Max();
            var options = new List<FloatMenuOption>();
            for (int level = 1; level <= 5; level++)
            {
                int chosen = level;
                string label = (BaseLevel(origin.pawn,origin.def.defName)==level?"✓ ":"")+NinjaLocalization.T("NAR_CastLevelOption", level, NinjutsuGrowth.Rank((level - 1) / 4f));
                if(BeastNinjutsuBoost.Bonus(origin.pawn,origin.def.defName)>0)
                    label+=NinjaLocalization.T("NBB_CastBoostOption",level+3);
                var option = new FloatMenuOption(label, level > maximum ? (Action)null : () =>
                {
                    foreach (Ability member in members)
                        (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game)).Set(member.pawn, member.def.defName, chosen);
                    afterChoice?.Invoke();
                });
                option.tooltip = new TipSignal(NinjaLocalization.T(level > maximum ? "NAR_CastLevelLocked" : "NAR_CastLevelHint"));
                options.Add(option);
            }
            return options;
        }
    }
}
