using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class NinjaSmokeZone:IExposable
    {
        public IntVec3 cell;public int until;public float radius=3.5f;
        public void ExposeData(){Scribe_Values.Look(ref cell,"cell");Scribe_Values.Look(ref until,"until");Scribe_Values.Look(ref radius,"radius",3.5f);}
    }
    public sealed class MapComponent_NinjaSmoke:MapComponent
    {
        public List<NinjaSmokeZone> zones=new List<NinjaSmokeZone>();
        public MapComponent_NinjaSmoke(Map map):base(map){}
        public void Add(IntVec3 cell,int ticks)
        {zones.Add(new NinjaSmokeZone{cell=cell,until=Find.TickManager.TicksGame+ticks,radius=3.5f});Draw(cell,3.5f);}
        private void Draw(IntVec3 cell,float radius)
        {for(int i=0;i<8;i++){var pos=cell.ToVector3Shifted()+new Vector3(Rand.Range(-radius,radius),0,Rand.Range(-radius,radius));FleckMaker.ThrowSmoke(pos,map,1.4f);}}
        public bool Covers(IntVec3 from,IntVec3 to)
        {
            if(zones.Count==0)return false;int now=Find.TickManager.TicksGame;
            return new ShootLine(from,to).Points().Any(c=>zones.Any(z=>z.until>now&&c.DistanceToSquared(z.cell)<=z.radius*z.radius));
        }
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;if(now%30!=0)return;
            zones.RemoveAll(z=>z==null||z.until<=now);foreach(var z in zones)Draw(z.cell,z.radius);
        }
        public override void ExposeData()
        {base.ExposeData();Scribe_Collections.Look(ref zones,"ninjaToolSmokeZones",LookMode.Deep);zones??=new List<NinjaSmokeZone>();}
    }
    public sealed class Projectile_NinjaSmokeBomb:Projectile_Explosive
    {
        internal static void TriggerSmoke(Map map,IntVec3 center,Thing launcher)
        {
            if(map==null)return;
            NinjaToolBursts164.Smoke(center,map,launcher);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaSmoke>(map))?.Add(center,Mathf.RoundToInt(Rand.RangeInclusive(720,960)*NinjaResearch156.SmokeDuration(launcher as Pawn)));
            GasUtility.AddGas(center,map,GasType.BlindSmoke,3.5f);
        }
        protected override void Explode()
        {TriggerSmoke(Map,Position,launcher);Destroy();}
    }
    [HarmonyPatch(typeof(ShotReport),nameof(ShotReport.HitReportFor))]
    public static class NinjaSmokeAccuracy
    {
        private static readonly AccessTools.StructFieldRef<ShotReport,float> Gas=AccessTools.StructFieldRefAccess<ShotReport,float>("factorFromCoveringGas");
        public static void Postfix(Thing caster,LocalTargetInfo target,ref ShotReport __result)
        {if((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaSmoke>(caster?.Map))?.Covers(caster.Position,target.Cell)==true)Gas(ref __result)=Math.Min(.2f,Gas(ref __result));}
    }
    public static class NinjaInventoryTools
    {
        public static bool IsTool(Thing t)=>t?.def?.defName=="NS_SmokeBomb"||t?.def?.defName=="NS_FlashBomb"||t?.def?.defName=="NS_ExplosiveTag";
        public static bool Has(Pawn p,Thing item)=>p!=null&&IsTool(item)&&!item.Destroyed&&item.stackCount>0&&
            (item.holdingOwner==p.inventory?.innerContainer||p.equipment?.AllEquipmentListForReading.Contains(item)==true||p.carryTracker?.CarriedThing==item);
        public static bool CanUse(Pawn p,Thing item)=>p?.Spawned==true&&p.IsColonistPlayerControlled&&!p.Dead&&!p.Downed&&!p.InMentalState&&Has(p,item);
        public static void Consume(Thing item){var used=item.SplitOff(1);used.Destroy(DestroyMode.Vanish);}
        public static bool Use(Pawn p,Thing item,IntVec3 cell)
        {
            if(!CanUse(p,item)||!cell.InBounds(p.Map))return false;
            if(item.def.defName=="NS_ExplosiveTag")
            {
                if(p.Position.DistanceToSquared(cell)>2||!cell.Standable(p.Map)||cell.GetEdifice(p.Map)!=null)return false;
                var def=DefDatabase<ThingDef>.GetNamed("NS_ExplosiveTagTrap");
                var trap=ThingMaker.MakeThing(def);trap.SetFaction(Faction.OfPlayer);
                try{GenSpawn.Spawn(trap,cell,p.Map,WipeMode.VanishOrMoveAside);if(!trap.Spawned)return false;}
                catch{if(!trap.Spawned&&!trap.Destroyed)trap.Destroy();return false;}
                Consume(item);return true;
            }
            if(p.Position.DistanceToSquared(cell)>1024||!GenSight.LineOfSight(p.Position,cell,p.Map,true))return false;
            var projectile=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(item.def.defName=="NS_SmokeBomb"?"NS_ProjSmokeBomb":"NS_ProjFlashBomb"));
            try
            {
                GenSpawn.Spawn(projectile,p.Position,p.Map);
                projectile.Launch(p,p.DrawPos,new LocalTargetInfo(cell),new LocalTargetInfo(cell),ProjectileHitFlags.All,false,item);
            }
            catch{if(!projectile.Destroyed)projectile.Destroy();return false;}
            Consume(item);return true;
        }
        public static IEnumerable<Thing> Held(Pawn p)=>(
            p?.inventory?.innerContainer?.Cast<Thing>()??Enumerable.Empty<Thing>())
            .Concat(p?.equipment?.AllEquipmentListForReading?.Cast<Thing>()??Enumerable.Empty<Thing>())
            .Concat(p?.carryTracker?.CarriedThing==null?Enumerable.Empty<Thing>():new[]{p.carryTracker.CarriedThing}).Distinct();
        public static Command_Action CommandFor(Pawn p,Thing item){
            var held=item;
            var command=new DeckAction163{
                defaultLabel=item.def.LabelCap,countLabel=Held(p).Where(t=>t.def==item.def).Sum(t=>t.stackCount).ToString(),
                defaultDesc=item.def.description,icon=item.def.uiIcon,
                action=()=>Find.Targeter.BeginTargeting(TargetingParameters.ForCell(),target=>{
                    if(!CanUse(p,held))return;
                    if(held.def.defName!="NS_ExplosiveTag"&&(p.Position.DistanceToSquared(target.Cell)>1024||!GenSight.LineOfSight(p.Position,target.Cell,p.Map,true))){
                        Messages.Message("NT_ToolOutOfRange".Translate(),MessageTypeDefOf.RejectInput,false);return;
                    }
                    if(held.def.defName=="NS_ExplosiveTag"&&(!target.Cell.Standable(p.Map)||target.Cell.GetEdifice(p.Map)!=null||
                        !p.CanReach(target.Cell,PathEndMode.Touch,Danger.Deadly))){
                        Messages.Message("NoPath".Translate(),MessageTypeDefOf.RejectInput,false);return;
                    }
                    p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_UseInventoryNinjaTool"),target.Cell,held));
                })
            };
            if(!CanUse(p,item))command.Disable("NDK_Unavailable".Translate());return command;
        }
        public static IEnumerable<Gizmo> Gizmos(Pawn p){
            if(p?.inventory==null||!p.IsColonistPlayerControlled||p.Dead||p.Downed)yield break;
            foreach(var item in Held(p).Where(IsTool).GroupBy(t=>t.def).Select(g=>g.First()).ToList())yield return CommandFor(p,item);
        }
        public static FloatMenuOption Pickup(Pawn p,Thing item)
        {
            if(p?.Spawned!=true||!p.IsColonistPlayerControlled||p.Dead||p.Downed||!IsTool(item)||!item.Spawned||item.Map!=p.Map)return null;
            var option=new FloatMenuOption("NT_PickupTool".Translate(item.LabelCap),()=>
            {var job=JobMaker.MakeJob(JobDefOf.TakeInventory,item);job.count=item.stackCount;p.jobs.TryTakeOrderedJob(job);});
            if(!p.CanReserveAndReach(item,PathEndMode.Touch,Danger.Some))return new FloatMenuOption(option.Label+" ("+"NoPath".Translate()+")",null);
            return option;
        }
    }
    public sealed class Verb_ConsumableNinjaTool:Verb_LaunchProjectile
    {
        protected override bool TryCastShot()
        {var item=EquipmentSource;bool success=item!=null&&base.TryCastShot();if(success&&!item.Destroyed)NinjaInventoryTools.Consume(item);return success;}
    }
    public sealed class JobDriver_InventoryNinjaTool:JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(()=>!NinjaInventoryTools.CanUse(pawn,job.targetB.Thing));
            if(job.targetB.Thing.def.defName=="NS_ExplosiveTag")yield return Toils_Goto.GotoCell(TargetIndex.A,PathEndMode.Touch);
            var use=ToilMaker.MakeToil("UseInventoryNinjaTool");use.defaultCompleteMode=ToilCompleteMode.Delay;use.defaultDuration=30;
            use.initAction=()=>pawn.rotationTracker.FaceCell(job.targetA.Cell);
            yield return use;
            yield return Toils_General.Do(()=>NinjaInventoryTools.Use(pawn,job.targetB.Thing,job.targetA.Cell));
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    public static class InventoryNinjaToolGizmos
    {public static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result){__result=__result.Concat(NinjaInventoryTools.Gizmos(__instance));}}
#if RIMWORLD_1_7
    public sealed class FloatMenuOptionProvider_NinjaToolPickup:FloatMenuOptionProvider
    {
        protected override bool Drafted=>true;
        protected override bool Undrafted=>true;
        protected override bool Multiselect=>false;
        public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing,FloatMenuContext context)
        {var option=NinjaInventoryTools.Pickup(context.FirstSelectedPawn,clickedThing);if(option!=null)yield return option;}
    }
#else
    [HarmonyPatch(typeof(Thing),nameof(Thing.GetFloatMenuOptions))]
    public static class NinjaToolPickupMenu
    {public static void Postfix(Thing __instance,Pawn selPawn,ref IEnumerable<FloatMenuOption> __result){var option=NinjaInventoryTools.Pickup(selPawn,__instance);if(option!=null)__result=__result.Concat(new[]{option});}}
#endif
}
