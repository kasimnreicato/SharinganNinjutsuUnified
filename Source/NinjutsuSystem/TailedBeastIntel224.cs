using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace NinjutsuSystem
{
    public static class TailedBeastIntel224
    {
        public const int Price=10000;
        private static bool purchasing;
        private static string T(string key,params NamedArgument[] args)=>("NSTI_"+key+"224").Translate(args).ToString();
        public static PawnKindDef Kind(int tails)=>DefDatabase<PawnKindDef>.AllDefsListForReading
            .FirstOrDefault(k=>TailedBeasts.Number(k.race)==tails);
        public static string Blocked(Building board,int tails)
        {
            if(!GameComponent_NinjaBounties.ValidBoard(board)||!board.Map.IsPlayerHome)return "NSTI_NoHome224";
            if(purchasing)return "NSTI_Busy224";
            if(!TailedBeastLedger.Valid(tails)||Kind(tails)==null||TailedBeasts.Registry==null||
                DefDatabase<QuestScriptDef>.GetNamedSilentFail("NS_TailedBeastManifestation")==null)return "NSTI_Failed224";
            if(TailedBeastMissions.Reserved(tails))return "NSTI_Reserved224";
            var record=TailedBeasts.Registry.Record(tails);
            if(record?.host!=null||TailedBeasts.Registry.Occupied(tails))return "NSTI_Occupied224";
            if(record?.reformAt>=0&&!record.rebirthReady)return "NSTI_Reforming224";
            return null;
        }
        private static bool Valid(Quest quest,int tails)=>quest!=null&&!quest.Historical&&
            quest.PartsListForReading.OfType<QuestPart_TailedBeastMission>().Any(p=>p.tails==tails&&
                p.site!=null&&!p.site.Destroyed&&TailedBeasts.Registry.CurrentIncarnation(tails,p.site.incarnation));
        public static bool TryPurchase(Building board,int tails,out Quest quest,out string reason)
        {
            quest=null;reason=Blocked(board,tails);if(reason!=null)return false;
            // Extract actual map/AE currency first, but only destroy it after a
            // matching available quest exists. Failed generation returns the same stacks.
            var map=board.Map;
            if(!RyoEconomy.TryTakeAvailable(map,RyoEconomy.Currency,Price,out var payment))
            {reason="NSTI_Money224";return false;}
            var before=new HashSet<Quest>(Find.QuestManager.QuestsListForReading);
            purchasing=true;bool committed=false;
            try
            {
                var slate=new Slate();slate.Set("map",map);slate.Set("points",0f);
                slate.Set(TailedBeastRebirthQuests.SlateKey,tails);
                try{quest=QuestUtility.GenerateQuestAndMakeAvailable(DefDatabase<QuestScriptDef>.GetNamed("NS_TailedBeastManifestation"),slate);}
                catch(Exception error)
                {
                    // Third-party availability callbacks can throw after adding
                    // a usable quest. Keep that result and charge exactly once.
                    quest=Find.QuestManager.QuestsListForReading.FirstOrDefault(q=>!before.Contains(q)&&Valid(q,tails));
                    Log.Warning("[NinjutsuSystem] Tailed beast intel generation: "+error.Message);
                }
                if(!Valid(quest,tails))
                {
                    if(quest!=null&&!quest.Historical)quest.End(QuestEndOutcome.Fail,false,false);
                    quest=null;reason="NSTI_Failed224";return false;
                }
                committed=true;
                foreach(var item in payment)if(!item.Destroyed)item.Destroy(DestroyMode.Vanish);
            }
            finally
            {
                purchasing=false;
                if(!committed)foreach(var item in payment)
                    OptionalStorageBridge.RestoreToMap(item,null,board.Position,map);
            }
            try{QuestUtility.SendLetterQuestAvailable(quest);}
            catch(Exception error){Log.Warning("[NinjutsuSystem] Tailed beast intel notification: "+error.Message);}
            return true;
        }
        public static void Open(Building board)
        {
            if(!GameComponent_NinjaBounties.ValidBoard(board))return;
            int available=RyoEconomy.CountAvailable(board.Map);
            var node=new DiaNode(T("Intro",Price,available));
            for(int i=1;i<=9;i++)
            {
                int tails=i;var kind=Kind(tails);if(kind==null)continue;
                var option=new DiaOption(T("Buy",kind.LabelCap,Price)) {resolveTree=true,action=()=>
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(T("Confirm",kind.LabelCap,Price),()=>
                    {
                        bool ok=TryPurchase(board,tails,out _,out string reason);
                        Messages.Message(ok?T("Success",kind.LabelCap):(reason??"NSTI_Failed224").Translate().ToString(),
                            ok?MessageTypeDefOf.PositiveEvent:MessageTypeDefOf.RejectInput,false);
                    }))};
                string blocked=Blocked(board,tails);
                if(blocked==null&&available<Price)blocked="NSTI_Money224";
                if(blocked!=null)option.Disable(blocked.Translate());
                node.options.Add(option);
            }
            node.options.Add(new DiaOption("Close".Translate()){resolveTree=true});
            Find.WindowStack.Add(new Dialog_NodeTree(node,title:T("Title")));
        }
    }
}
