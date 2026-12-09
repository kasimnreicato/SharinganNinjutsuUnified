using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class TailedBeastRecord
    {
        public int incarnation, reformAt=-1, nextRebirthQuest;
        internal int nextIdentityCheck;
        public bool rebirthReady;
        public List<int> retiredIdentities=new List<int>();
        private void ExposeRebirth()
        {
            Scribe_Values.Look(ref incarnation,"rebirthIncarnation");
            Scribe_Values.Look(ref reformAt,"rebirthReformAt",-1);
            Scribe_Values.Look(ref nextRebirthQuest,"rebirthNextQuest");
            Scribe_Values.Look(ref rebirthReady,"rebirthReady");
            Scribe_Collections.Look(ref retiredIdentities,"rebirthRetiredIdentities",LookMode.Value);
            retiredIdentities??=new List<int>();
        }
    }
    public sealed partial class GameComponent_TailedBeasts
    {
        public const int RebirthDelay=15*60000;
        public bool Reforming(int tails)
        {var r=Record(tails);return r!=null&&(r.reformAt>=0||r.rebirthReady);}
        public bool RetiredIdentity(Pawn pawn)=>pawn!=null&&
            Record(TailedBeasts.Number(pawn))?.retiredIdentities.Contains(pawn.thingIDNumber)==true;
        public bool CurrentIncarnation(int tails,int incarnation)=>(Record(tails)?.incarnation??0)==incarnation;
        public static List<Pawn> KnownBeasts()
        {
            var result=PawnsFinder.All_AliveOrDead.Where(TailedBeasts.IsUnique).ToList();
            foreach(var map in Find.Maps)
                if(map.listerThings!=null)
                    result.AddRange(map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>()
                        .Select(c=>c.InnerPawn).Where(TailedBeasts.IsUnique));
            return result.Distinct().ToList();
        }
        // Recover references before host reconciliation. Living off-map/sealed beasts never become rebirths.
        private void ReconcileRebirth()
        {
            var known=KnownBeasts();
            foreach(var r in records.Where(r=>r!=null))
            {
                r.nextIdentityCheck=Find.TickManager.TicksGame+60000;
                if(r.beast==null&&r.pawnId>0)
                    r.beast=known.FirstOrDefault(p=>p.thingIDNumber==r.pawnId&&!r.retiredIdentities.Contains(p.thingIDNumber));
                if(r.pawnId<=0&&r.beast!=null)Claim(r.beast);
            }
            foreach(var beast in known.Where(p=>!p.Destroyed))
                if(Record(TailedBeasts.Number(beast))==null)Claim(beast);
        }
        public void NoteDeath(Pawn beast)
        {
            if(beast?.Dead!=true||!IsRegistered(beast))return;
            BeginRebirth(Record(TailedBeasts.Number(beast)),Find.TickManager.TicksGame);
        }
        private void BeginRebirth(TailedBeastRecord r,int now)
        {
            if(r==null||r.rebirthReady||r.reformAt>=0||r.pawnId<=0)return;
            int death=r.beast?.Corpse?.timeOfDeath??-1;
            if(death<0||death>now)death=now;
            r.reformAt=(int)Math.Min(int.MaxValue,(long)death+RebirthDelay);
            TailedBeastRebirthQuests.EndPrevious(r.tails,r.incarnation);
            if(Current.ProgramState==ProgramState.Playing)
                Messages.Message("NSTB_RebirthDispersed".Translate(BeastName(r.tails),Math.Max(0,r.reformAt-now).ToStringTicksToPeriod()),
                    MessageTypeDefOf.NeutralEvent,false);
        }
        private static string BeastName(int tails)=>DefDatabase<PawnKindDef>.AllDefsListForReading
            .FirstOrDefault(k=>TailedBeasts.Number(k.race)==tails)?.LabelCap.ToString()??tails.ToString();
        public void TickRebirth()=>TickRebirth(true);
        public void TickRebirth(bool offerMissions)
        {
            int now=Find.TickManager.TicksGame;List<Pawn> known=null;
            foreach(var r in records.Where(r=>r!=null).ToList())
            {
                if(r.beast!=null&&!r.beast.Dead&&!r.beast.Destroyed)
                {r.reformAt=-1;r.rebirthReady=false;continue;}
                // A missing old reference is recoverable only after checking all world/map/caravan holders.
                if(r.beast==null&&r.pawnId>0&&now>=r.nextIdentityCheck)
                {
                    r.nextIdentityCheck=(int)Math.Min(int.MaxValue,(long)now+60000);
                    known??=KnownBeasts();
                    var found=known.FirstOrDefault(p=>p.thingIDNumber==r.pawnId&&!RetiredIdentity(p));
                    if(found!=null){r.beast=found;if(!found.Dead&&!found.Destroyed)continue;}
                }
                if(r.pawnId>0&&!r.rebirthReady)BeginRebirth(r,now);
                if(r.reformAt>=0&&now>=r.reformAt&&!FinishRebirth(r,now,known??=KnownBeasts()))continue;
                if(!offerMissions||!r.rebirthReady||now<r.nextRebirthQuest)continue;
                r.nextRebirthQuest=(int)Math.Min(int.MaxValue,(long)now+60000);
                TailedBeastRebirthQuests.TryOffer(r.tails);
            }
        }
        private bool FinishRebirth(TailedBeastRecord r,int now,List<Pawn> known)
        {
            // Check the complete world once at transition, never free a slot while a living incarnation exists.
            var alive=known.FirstOrDefault(p=>TailedBeasts.Number(p)==r.tails&&!p.Dead&&!p.Destroyed&&!RetiredIdentity(p));
            if(alive!=null)
            {
                if(r.beast==null||r.beast.Dead||r.beast.Destroyed)
                {
                    int old=r.pawnId;
                    if(old!=alive.thingIDNumber)
                    {
                        if(old>0&&!ledger.Release(r.tails,old))return false;
                        if(old>0&&!r.retiredIdentities.Contains(old))r.retiredIdentities.Add(old);
                        r.beast=null;r.pawnId=0;
                    }
                    Claim(alive);
                }
                r.reformAt=-1;r.rebirthReady=false;return false;
            }
            if(r.host!=null)JinchurikiHost.ClearHost(r.host,r);
            TailedBeastRebirthQuests.EndPrevious(r.tails,r.incarnation);
            if(r.pawnId>0)
            {
                if(!ledger.Release(r.tails,r.pawnId))return false;
                if(!r.retiredIdentities.Contains(r.pawnId))r.retiredIdentities.Add(r.pawnId);
            }
            if(r.beast!=null&&Find.WorldPawns!=null)Find.WorldPawns.ForcefullyKeptPawns.Remove(r.beast);
            r.beast=null;r.pawnId=0;ClearChibaku(r);
            r.reservoir=new TailedBeastReservoir();r.incarnation++;
            r.reformAt=-1;r.rebirthReady=true;r.nextRebirthQuest=now;
            return true;
        }
    }
    public static class TailedBeastRebirthQuests
    {
        public const string SlateKey="tailedBeastRebirth";
        public static void EndPrevious(int tails,int incarnation)
        {
            var quests=Find.QuestManager?.QuestsListForReading;
            if(quests==null)return;
            foreach(var q in quests.Where(q=>!q.Historical&&q.PartsListForReading.OfType<QuestPart_TailedBeastMission>()
                .Any(p=>p.tails==tails&&(p.site?.incarnation??0)==incarnation)).ToList())
                q.End(QuestEndOutcome.Fail,false,false);
        }
        public static bool TryOffer(int tails)
        {
            if(TailedBeasts.Registry?.Reforming(tails)!=true||TailedBeasts.Registry.Occupied(tails))return false;
            if(TailedBeastMissions.Reserved(tails))return true;
            Map home=Find.AnyPlayerHomeMap;
            var script=DefDatabase<QuestScriptDef>.GetNamedSilentFail("NS_TailedBeastManifestation");
            if(home==null||script==null)return false;
            Quest quest=null;
            try
            {
                var slate=new Slate();slate.Set("map",home);slate.Set("points",0f);slate.Set(SlateKey,tails);
                quest=QuestUtility.GenerateQuestAndMakeAvailable(script,slate);
                bool valid=quest?.PartsListForReading.OfType<QuestPart_TailedBeastMission>().Any(p=>p.tails==tails&&
                    p.site!=null&&TailedBeasts.Registry.CurrentIncarnation(tails,p.site.incarnation))==true&&!quest.Historical;
                if(!valid){if(quest!=null&&!quest.Historical)quest.End(QuestEndOutcome.Fail,false,false);return false;}
                QuestUtility.SendLetterQuestAvailable(quest);
                return true;
            }
            catch(Exception error)
            {
                // An already-created matching quest remains reserved even if its notification failed.
                if(quest?.PartsListForReading.OfType<QuestPart_TailedBeastMission>().Any(p=>p.tails==tails)==true&&!quest.Historical)return true;
                if(quest!=null&&!quest.Historical)quest.End(QuestEndOutcome.Fail,false,false);
                Log.Warning("[NinjutsuSystem] Tailed beast rebirth quest deferred: "+error.Message);
                return false;
            }
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    public static class TailedBeastRebirthDeath
    {public static void Postfix(Pawn __instance){if(TailedBeasts.IsUnique(__instance))TailedBeasts.Registry?.NoteDeath(__instance);}}
    [HarmonyPatch]
    public static class TailedBeastRetiredResurrection
    {
        public static IEnumerable<MethodBase> TargetMethods()=>typeof(ResurrectionUtility)
            .GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>m.Name.StartsWith("TryResurrect",StringComparison.Ordinal)&&m.ReturnType==typeof(bool)&&
                m.GetParameters().Length>0&&m.GetParameters()[0].ParameterType==typeof(Pawn));
        public static bool Prefix(Pawn __0,ref bool __result)
        {
            if(TailedBeasts.Registry?.RetiredIdentity(__0)!=true)return true;
            __result=false;
            if(Current.ProgramState==ProgramState.Playing)
                Messages.Message("NSTB_RebirthOldBody".Translate(),MessageTypeDefOf.RejectInput,false);
            return false;
        }
    }
}
