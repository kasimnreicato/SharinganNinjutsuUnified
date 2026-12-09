using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Thing_PuppetVessel227:ThingWithComps,IThingHolder,ISuspendableThingHolder
    {
        ThingOwner<Pawn> content;
        public Thing_PuppetVessel227(){content=new ThingOwner<Pawn>(this,false,LookMode.Deep);}
        public Pawn Puppet=>content.Count>0?content[0]:null;
        public bool Broken=>def.GetModExtension<PuppetVesselProperties227>()?.broken==true;
        public bool IsContentsSuspended=>true;
        internal bool autoReleaseAfterTravel;
        internal bool resumeControlAfterTravel;
        
        public ThingOwner GetDirectlyHeldThings()=>content;
        public void GetChildHolders(List<IThingHolder> children)=>ThingOwnerUtility.AppendThingHoldersFromThings(children,content);
        public bool Hold(Pawn p)=>p!=null&&content.Count==0&&content.TryAdd(p,false);
        public Pawn Take(){var p=Puppet;if(p!=null)content.Remove(p);return p;}
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref content, "puppetPayload227", this);
            Scribe_Values.Look(ref autoReleaseAfterTravel, "autoReleaseAfterTravel232");
            Scribe_Values.Look(ref resumeControlAfterTravel, "resumeControlAfterTravel232");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                content ??= new ThingOwner<Pawn>(this, false, LookMode.Deep);
        }
        public override string GetInspectString()=>base.GetInspectString()+"\n"+(Puppet==null?"空容器":Puppet.LabelShort+" · "+Puppets227.TierName(Puppets227.Profile(Puppet).tier)+"\n主人："+(Puppets227.Profile(Puppet).master?.LabelShort??"未绑定"))+(Broken?"\n已损坏：送至傀儡制作站维修":"");
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            if(Puppet==null)yield break;
            yield return new Command_Action{icon=PuppetBehaviour228.Icon("Bind"),defaultLabel="绑定傀儡师",action=()=>Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetHumans=true,canTargetAnimals=false,canTargetMechs=false,validator=t=>Puppets227.Qualified(t.Thing as Pawn)},t=>{if(!GameComponent_Puppets227.Current.Bind(Puppet,t.Pawn,out var why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);})};
            if(!Broken)yield return new Command_Action{icon=PuppetBehaviour228.Icon("Activate"),defaultLabel="释放傀儡",action=()=>{if(!PuppetStorage227.Release(this,out var why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);}};
            yield return new Command_Action{icon=PuppetBehaviour228.Icon("Control"),defaultLabel="傀儡控制",action=()=>Puppets227.Open(Puppets227.Profile(Puppet)?.master)};
        }
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            if(Puppet!=null){var p=Puppet;var d=Puppets227.Profile(p);if(d!=null)d.discarding=true;content.Remove(p);p.Destroy(DestroyMode.Vanish);}
            base.Destroy(mode);
        }
    }
    public static class PuppetStorage227
    {
        public static string ScrollDef(PuppetTier227 tier)=>new[]{"NS_PuppetScrollBasic","NS_PuppetScrollIntermediate","NS_PuppetScrollHuman","NS_PuppetScrollSix"}[(int)tier];
        public static Thing_PuppetVessel227 Vessel(Pawn p)=>p?.holdingOwner?.Owner as Thing_PuppetVessel227;
        public static bool Recall(Pawn p,out string reason)
        {
            var d=Puppets227.Profile(p);reason="傀儡无效";if(d==null||p?.Spawned!=true||d.pendingBreak)return false;
            if(!Puppets227.Ready(d.master)||!Puppets227.InRange(d.master,p.Position,p.Map,d.tier)){reason="只能收回主人同图有效半径内的傀儡";return false;}
            return Pack(p, d, false, out reason);
        }

        internal static bool PackForTravel(Pawn puppet)
        {
            var data = Puppets227.Profile(puppet);
            return data != null && puppet.Spawned && !puppet.Dead && !data.pendingBreak &&
                Pack(puppet, data, true, out _);
        }

        private static bool Pack(Pawn puppet, HediffComp_Puppet227 data, bool travelling, out string reason)
        {
            Map map = puppet.Map;
            IntVec3 cell = puppet.Position;
            if (puppet.carryTracker?.CarriedThing != null &&
                !puppet.carryTracker.TryDropCarriedThing(cell, ThingPlaceMode.Near, out _))
            {
                reason = "携带物无法放下";
                return false;
            }

            var def = DefDatabase<ThingDef>.GetNamed(ScrollDef(data.tier));
            var vessel = (Thing_PuppetVessel227)ThingMaker.MakeThing(def, data.material ?? ThingDefOf.Steel);
            vessel.autoReleaseAfterTravel = travelling;
            vessel.resumeControlAfterTravel = travelling && data.wanted;
            puppet.DeSpawn();
            if (!vessel.Hold(puppet))
            {
                GenSpawn.Spawn(puppet, cell, map);
                vessel.Destroy();
                reason = "无法收纳傀儡";
                return false;
            }

            data.wanted = false;
            Puppets227.Shutdown(puppet, "已封存");
            var manager = GameComponent_Puppets227.Current;
            if (!manager.StoreBound(vessel))
            {
                // Keep the original instance recoverable if another mod vetoes storage.
                manager.Secure(vessel, null, map, cell);
                reason = "无法保存绑定卷轴";
                return false;
            }
            if (!travelling) FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, 1f);
            reason = null;
            return true;
        }

        internal static void ReleaseAfterTravel(Pawn puppet)
        {
            var vessel = Vessel(puppet);
            if (vessel?.autoReleaseAfterTravel == true)
                Release(vessel, true, out _);
        }

        public static bool Release(Thing_PuppetVessel227 vessel, out string reason) => Release(vessel, false, out reason);

        private static bool Release(Thing_PuppetVessel227 vessel, bool arriving, out string reason)
        {
            Pawn p=vessel?.Puppet;var d=Puppets227.Profile(p);reason="需要绑定合格的傀儡师";if(d==null||vessel.Broken||!Puppets227.Ready(d.master))return false;
            Pawn owner=d.master;
            var manager = GameComponent_Puppets227.Current;
            if(vessel.ParentHolder!=manager&&vessel.ParentHolder!=owner.inventory?.innerContainer.Owner&&vessel.MapHeld!=owner.Map){reason="卷轴不在主人所在地图";return false;}
            if(vessel.Spawned&&(!owner.CanReach(vessel,Verse.AI.PathEndMode.Touch,Danger.Some)||owner.Position.DistanceToSquared(vessel.Position)>9)){reason="请靠近卷轴（3格内）或放入随身背包";return false;}
            IntVec3 cell=AnimalContracts166.SpawnCell(p,owner.Map,owner.Position);if(!cell.IsValid){reason="附近没有安全出现位置";return false;}
            bool activate = !arriving || vessel.resumeControlAfterTravel;
            if (activate && !manager.CanActivateAt(p, owner.Map, cell, out reason)) return false;
            vessel.Take();
            try{GenSpawn.Spawn(p,cell,owner.Map);}
            catch{if(!p.Spawned)vessel.Hold(p);throw;}
            if(activate&&!manager.Activate(p,out reason)){p.DeSpawn();vessel.Hold(p);return false;}
            reason = null;
            if (!vessel.Spawned) vessel.holdingOwner?.Remove(vessel);vessel.Destroy();FleckMaker.ThrowSmoke(cell.ToVector3Shifted(),owner.Map,1f);return true;
        }
    }
    public static class PuppetFactory227
    {
        public static Pawn Artificial(PuppetTier227 tier,ThingDef material,ThingDef appearanceRace=null)
        {
            // 先生成中立人类构架，再加入玩家派系，避免派系种族替换模组把木/钢机关随机替换成殖民者种族。
            var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PuppetAppearance229.Kind(appearanceRace??ThingDefOf.Human),Faction.OfAncients,forceGenerateNewPawn:true,canGeneratePawnRelations:false,mustBeCapableOfViolence:true,allowFood:false,allowAddictions:false,fixedBiologicalAge:25,forceNoBackstory:true));
            if(p==null)throw new InvalidOperationException("无法生成机关框架，请检查种族生成兼容补丁");
            if(p.Faction!=Faction.OfPlayer)p.SetFaction(Faction.OfPlayer);
            p.Name=new NameSingle(Puppets227.TierName(tier)+"机关傀儡");
            if(p.story?.traits!=null)foreach(var t in p.story.traits.allTraits.ToList())p.story.traits.RemoveTrait(t);
            p.apparel?.DestroyAll();p.equipment?.DestroyAllEquipment();p.inventory?.innerContainer.ClearAndDestroyContents();var d=Puppets227.Make(p,tier,material);d.sourceName="人工机关构架";PuppetBehaviour228.Normalize(p,true);Puppets227.Template(p,tier);return p;
        }
        /// <summary>沿用尸体内原Pawn，保留精确BodyPartRecord、血继基因、眼部Comp及神威等自定义数据。</summary>
        public static Pawn FromCorpse(Corpse corpse,PuppetTier227 tier,ThingDef material) => FromCorpse(corpse, tier, material, null);

        internal static Pawn FromCorpse(Corpse corpse,PuppetTier227 tier,ThingDef material,Pawn worker)
        {
            Pawn p=corpse?.InnerPawn;if(p==null||!p.RaceProps.Humanlike||p.Discarded||Puppets227.Profile(p)!=null)throw new InvalidOperationException("需要可用的人形尸体");
            ReturnCorpseGear(p, corpse, worker);
            string sourceName=p.LabelShort,sourceId=p.ThingID;Faction faction=p.Faction;
            var retained=p.health.hediffSet.hediffs.Where(h=>h.def.defName.StartsWith("SC_")||h.def.defName.StartsWith("NS_")).ToList();
            if(!ResurrectionUtility.TryResurrect(p,new ResurrectionParams{dontSpawn=true,restoreMissingParts=true}))throw new InvalidOperationException("尸体无法改造");
            foreach(var h in retained)if(!(h is Hediff_Injury)&&!(h is Hediff_MissingPart)&&!p.health.hediffSet.hediffs.Contains(h))p.health.AddHediff(h,h.Part);
            if(p.Faction!=Faction.OfPlayer)p.SetFaction(Faction.OfPlayer);var d=Puppets227.Make(p,tier,material);d.sourceName=sourceName;d.sourceId=sourceId;d.sourceFaction=faction;Puppets227.Template(p,tier);return p;
        }
        // 把尸体原件交回地图或制作者，随后只改造躯体。晋升另行转入旧傀儡实际装备。
        private static void ReturnCorpseGear(Pawn pawn, Corpse corpse, Pawn worker)
        {
            Map map = corpse.MapHeld ?? worker?.MapHeld;
            IntVec3 cell = corpse.MapHeld != null ? corpse.PositionHeld : worker?.PositionHeld ?? IntVec3.Invalid;
            var recipient = worker?.inventory?.innerContainer;
            foreach (var tracker in new IThingHolder[] { pawn.apparel, pawn.equipment, pawn.inventory })
            {
                var container = tracker?.GetDirectlyHeldThings();
                if (container == null)
                    continue;
                foreach (var item in container.ToArray())
                {
                    if (map != null && cell.InBounds(map) &&
                        container.TryDrop(item, cell, map, ThingPlaceMode.Near, out _))
                        continue;
                    if (recipient != null && container.TryTransferToContainer(item, recipient, false))
                        continue;
                    throw new InvalidOperationException("无法放回尸体的装备或随身物品");
                }
            }
        }

        public static void TransferEquipment(Pawn source,Pawn target)
        {
            if(source==null||target==null||source==target)return;
            foreach(var a in source.apparel?.WornApparel.ToList()??new List<Apparel>()){if(!source.apparel.GetDirectlyHeldThings().Remove(a))continue;if(target.apparel.WornApparel.All(b=>ApparelUtility.CanWearTogether(a.def,b.def,target.RaceProps.body)))target.apparel.Wear(a,false);else target.inventory.innerContainer.TryAdd(a,false);}
            foreach(var e in source.equipment?.AllEquipmentListForReading.ToList()??new List<ThingWithComps>()){if(!source.equipment.GetDirectlyHeldThings().Remove(e))continue;if(target.equipment.Primary==null)target.equipment.AddEquipment(e);else target.inventory.innerContainer.TryAdd(e);}
            if(source.inventory!=null)foreach(var t in source.inventory.innerContainer.ToList()){source.inventory.innerContainer.Remove(t);target.inventory.innerContainer.TryAdd(t);}
            if(source.abilities!=null&&target.abilities!=null)foreach(var a in source.abilities.AllAbilitiesForReading)if(target.abilities.GetAbility(a.def)==null)target.abilities.GainAbility(a.def);
        }
    }
}
