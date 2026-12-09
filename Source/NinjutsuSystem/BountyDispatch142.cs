using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class BountyContract
    {
        public float evaluationScore=-1;
        public int evaluationRules;
        public BountyCargoHolder cargo;
        public bool cargoLoaded,cargoDelivered;
        public bool HasCargo=>cargo?.goods?.Count>0;
        public BountyCargoHolder Cargo=>cargo??=new BountyCargoHolder(this);
        private void ExposeDispatch()
        {
            Scribe_Values.Look(ref evaluationScore,"dispatchEvaluation",-1f);
            Scribe_Values.Look(ref evaluationRules,"dispatchEvaluationRules",0);
            Scribe_Values.Look(ref cargoLoaded,"dispatchCargoLoaded");
            Scribe_Values.Look(ref cargoDelivered,"dispatchCargoDelivered");
            Scribe_Deep.Look(ref cargo,"dispatchCargo",this);
        }
    }
    public static partial class BountyEvaluation
    {
        public static float Training(float points)=>float.IsNaN(points)||float.IsInfinity(points)?0:
            100f*(Math.Max(0,points)/(Math.Max(0,points)+100f));
        public static float[] Values(Pawn p)
        {
            var c=ChakraUtility.Comp(p);
            var b=p?.health?.hediffSet?.hediffs.Select(h=>h.TryGetComp<HediffComp_Taijutsu>()).FirstOrDefault(x=>x!=null);
            return new[]{c?.sealControl??0,c?.TrainedCapacity??0,c?.natureMastery??0,b?.strength??0,b?.agility??0,b?.endurance??0,
                c?.GenjutsuTraining??0,NinjaAttributes.KnowledgePoints(p)};
        }
        public static float Score(Pawn p)
        {if(p==null)return 0;var v=Values(p);return (float)Math.Round((v.Sum(Training))/8d,1,MidpointRounding.AwayFromZero);}
        public static float Team(IEnumerable<Pawn> squad)
        {var members=squad?.Where(p=>p!=null).Distinct().ToList();return members?.Count>0?(float)Math.Round(members.Sum(p=>(double)Score(p)),1,MidpointRounding.AwayFromZero):0;}
        public static string Grade(float score)=>score>=80?"S":score>=60?"A":score>=40?"B":"C";
        public static void Lock(BountyContract c)
        {
            if(c?.offer==null||c.offer.rules<=0)return;
            // Already earned rewards retain their old settlement; active contracts migrate once.
            if(c.evaluationRules==0&&c.state!=BountyState.Active)return;
            if(c.evaluationRules==0)
            {
                if(c.evaluationScore>=0)c.evaluationScore=(float)Math.Round((double)c.evaluationScore*c.squad.Where(p=>p!=null).Distinct().Count(),1,MidpointRounding.AwayFromZero);
                c.evaluationRules=1;
            }
            if(c.evaluationScore<0)c.evaluationScore=Team(c.squad);
            _=c.offer.RequiredScore;
        }
        public static float FinalScore(BountyContract c)
        {Lock(c);float score=Math.Max(0,c.evaluationScore-(c.injured?10:0));return c.casualties?Math.Min(39,score):score;}
        public static string Details(Pawn p)
        {
            var v=Values(p);return "NBC_EvaluationValues".Translate(v[0].ToString("0.#"),v[1].ToString("0.#"),v[2].ToString("0.#"),
                v[3].ToString("0.#"),v[4].ToString("0.#"),v[5].ToString("0.#"),v[6].ToString("0.#"),v[7].ToString("0.#")).ToString();
        }
        public static string Preview(BountyOffer offer,IEnumerable<Pawn> squad)
        {
            var members=squad?.Where(p=>p!=null).Distinct().ToList()??new List<Pawn>();
            float score=Team(members);double ratio=members.Count==0?0:Ratio(score,offer.RequiredScore);
            int gross=Scaled(offer.reward,ratio);
            return "NBC_Preview145".Translate(offer.RequiredScore,score.ToString("0.0"),BountySettlement.ColonyShare(BountySettlement.CashGross(gross,offer)),BountyTraining.Experience(offer),
                ratio<1?"NBC_Percent145".Translate((ratio*100).ToString("0.#")).ToString():"").ToString();
        }
    }
    public sealed class BountyCargoHolder:IExposable,IThingHolder,ISuspendableThingHolder
    {
        private BountyContract owner;
        public ThingOwner<Thing> goods;
        public BountyCargoHolder(BountyContract owner){this.owner=owner;goods=new ThingOwner<Thing>(this,false,LookMode.Deep);}
        public bool IsContentsSuspended=>true;
        public IThingHolder ParentHolder=>owner;
        public ThingOwner GetDirectlyHeldThings()=>goods;
        public void GetChildHolders(List<IThingHolder> children)=>ThingOwnerUtility.AppendThingHoldersFromThings(children,goods);
        public void ExposeData(){Scribe_Deep.Look(ref goods,"goods",this);goods??=new ThingOwner<Thing>(this,false,LookMode.Deep);}
    }
    public static class BountyCargo
    {
        public static bool IsDelivery(BountyContract c)=>c?.offer?.rules>0&&c.offer.task==BountyTask.Delivery;
        public static bool Sufficient(Map map,BountyOffer offer)=>offer.Requirements.All(x=>x?.def!=null&&x.count>0)&&
            offer.Requirements.GroupBy(x=>x.def).All(g=>g.Sum(x=>(long)x.count)<=RyoEconomy.CountAvailable(map,g.Key));
        public static bool Load(BountyContract c,Map map)
        {
            if(!IsDelivery(c)||c.cargoLoaded)return true;
            if(c.HasCargo){Return(c,map);if(c.HasCargo)return false;}
            if(!Sufficient(map,c.offer))return false;
            try
            {
                foreach(var need in c.offer.Requirements.GroupBy(x=>x.def))
                {
                    long required=need.Sum(x=>(long)x.count);
                    if(required>int.MaxValue||!RyoEconomy.TryTakeAvailable(map,need.Key,(int)required,out List<Thing> parts))
                        throw new InvalidOperationException("Delivery supplies changed.");
                    for(int i=0;i<parts.Count;i++)
                    {
                        Thing part=parts[i];
                        if(part==null||part.Destroyed)throw new InvalidOperationException("Cargo split invalid.");
                        if(!c.Cargo.goods.TryAdd(part,false))
                        {
                            for(int j=i;j<parts.Count;j++)
                                OptionalStorageBridge.RestoreToMap(parts[j],null,map.Center,map);
                            throw new InvalidOperationException("Cargo transfer rejected.");
                        }
                    }
                }
                c.cargoLoaded=true;return true;
            }
            catch(Exception error)
            {Log.Warning("[NinjutsuSystem] Delivery cargo retained for return: "+error.Message);Return(c,map);return false;}
        }
        public static bool Complete(BountyContract c)
        {
            if(!IsDelivery(c)||c.cargoDelivered)return true;
            if(!c.cargoLoaded||!c.HasCargo)return false;
            foreach(var item in c.Cargo.goods.ToList()){c.Cargo.goods.Remove(item);item.Destroy(DestroyMode.Vanish);}
            c.cargoDelivered=true;return true;
        }
        public static bool Return(BountyContract c,Map map)
        {
            if(!c.HasCargo)return true;if(map==null)return false;
            var near=map.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position??map.Center;
            foreach(var item in c.Cargo.goods.ToList())
            {
                var cell=GenRadial.RadialCellsAround(near,12,true).Where(x=>x.InBounds(map)&&x.Standable(map)&&!x.Fogged(map)&&
                    x.GetEdifice(map)==null&&x.GetItemCount(map)==0&&GenSpawn.CanSpawnAt(item.def,x,map)).DefaultIfEmpty(IntVec3.Invalid).First();
                if(!cell.IsValid)break;
                c.Cargo.goods.Remove(item);
                try{GenSpawn.Spawn(item,cell,map,WipeMode.VanishOrMoveAside);}
                catch(Exception error){Log.Warning("[NinjutsuSystem] Delivery cargo return deferred: "+error.Message);}
                if(!item.Spawned&&!item.Destroyed)c.Cargo.goods.TryAdd(item,false);
            }
            if(!c.HasCargo)c.cargoLoaded=false;
            return !c.HasCargo;
        }
    }
}
