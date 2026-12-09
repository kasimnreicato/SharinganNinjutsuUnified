using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public class SharinganInjuryCredit : IExposable
    {
        public Pawn victim,owner;
        public Hediff injury;
        public void ExposeData()
        {
            Scribe_References.Look(ref victim,"victim");Scribe_References.Look(ref owner,"owner");Scribe_References.Look(ref injury,"injury");
        }
    }
    public class GameComponent_SharinganCombatCredit : GameComponent
    {
        private List<SharinganInjuryCredit> records=new List<SharinganInjuryCredit>();
        public GameComponent_SharinganCombatCredit(Game game){}
        public static Pawn Owner(Thing source)
        {
            for(int i=0;i<4&&source!=null;i++)
            {
                if(source is Pawn pawn)return NinjutsuSystem.CloneTacticsPolicy.Source(pawn)??pawn;
                if(source is Fire fire){source=fire.instigator;continue;}
                if(source is Projectile projectile){source=projectile.Launcher;continue;}
                return null;
            }
            return null;
        }
        public bool HasRecord(Pawn victim)=>records.Any(r=>r.victim==victim);
        public void Record(Pawn victim,Hediff injury,Pawn owner)
        {
            records.RemoveAll(r=>r.injury==injury);
            if(owner!=null)records.Add(new SharinganInjuryCredit{victim=victim,injury=injury,owner=owner});
        }
        public void Forget(Pawn victim)=>records.RemoveAll(r=>r.victim==victim);
        private void Prune()=>records.RemoveAll(r=>r.victim==null||r.owner==null||r.victim.Dead||
            r.injury==null||r.victim.health?.hediffSet?.hediffs.Contains(r.injury)!=true);
        public override void GameComponentTick()
        {
            if(Find.TickManager.TicksGame%2500==0)Prune();
        }
        public Pawn DelayedOwner(Pawn victim,Hediff culprit)
        {
            var injuries=victim.health?.hediffSet?.hediffs;
            if(injuries==null)return null;
            if(culprit is Hediff_Injury)
                return injuries.Contains(culprit)?records.FirstOrDefault(r=>r.victim==victim&&r.injury==culprit)?.owner:null;
            // Only a lethal blood-loss death may use surviving wound attribution.
            // Unrelated disease, starvation, old age and healed wounds grant no credit.
            if(culprit!=null&&culprit.def?.defName!="BloodLoss")return null;
            if((injuries.FirstOrDefault(h=>h.def?.defName=="BloodLoss")?.Severity??0f)<.999f)return null;
            return injuries.OfType<Hediff_Injury>().Where(h=>h.BleedRate>0f)
                .GroupBy(h=>records.FirstOrDefault(r=>r.victim==victim&&r.injury==h)?.owner)
                .OrderByDescending(g=>g.Sum(h=>h.BleedRate)).Select(g=>g.Key).FirstOrDefault();
        }
        public override void ExposeData()
        {
            if(Scribe.mode==LoadSaveMode.Saving)Prune();
            Scribe_Collections.Look(ref records,"sharinganInjuryCredit",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)records=records??new List<SharinganInjuryCredit>();
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class SharinganInjuryCreditPatch
    {
        internal sealed class DamageState
        {
            public Pawn victim,owner;
            public Dictionary<Hediff,float> before;
        }
        private static void Prefix(Thing __instance,DamageInfo dinfo,out DamageState __state)
        {
            __state=null;
            if(!(__instance is Pawn victim)||victim.Dead||dinfo.Amount<=0f||!dinfo.Def.harmsHealth)return;
            var ledger=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_SharinganCombatCredit>(Current.Game));
            Pawn owner=GameComponent_SharinganCombatCredit.Owner(dinfo.Instigator);
            bool hasEye=owner?.health?.hediffSet?.hediffs.Any(h=>h.TryGetComp<HediffComp_SharinganEvolution>()!=null)==true;
            bool canTrainPuppeteer = NinjutsuSystem.Puppets227.OperatorForHostileKill(owner, victim) != null;
            if(ledger==null||!hasEye&&!canTrainPuppeteer&&!ledger.HasRecord(victim))return;
            __state=new DamageState{victim=victim,owner=owner,
                before=victim.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToDictionary(h=>(Hediff)h,h=>h.Severity)};
        }
        private static void Postfix(DamageWorker.DamageResult __result,DamageState __state)
        {
            if(__state==null||__state.victim.Dead||__result.totalDamageDealt<=0f)return;
            var ledger=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_SharinganCombatCredit>(Current.Game));
            foreach(var injury in __state.victim.health.hediffSet.hediffs.OfType<Hediff_Injury>())
                if(!__state.before.TryGetValue(injury,out float prior)||injury.Severity>prior)
                    ledger.Record(__state.victim,injury,__state.owner);
        }
    }
}
