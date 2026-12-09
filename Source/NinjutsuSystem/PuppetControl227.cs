using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class GameComponent_Puppets227:GameComponent,IThingHolder
    {
        public List<Pawn> puppets=new List<Pawn>();
        readonly Dictionary<Pawn,int> used=new Dictionary<Pawn,int>(),six=new Dictionary<Pawn,int>(),sixPathMask=new Dictionary<Pawn,int>();
        public bool HasSixPath(Pawn master,PuppetPath227 path,Pawn exclude=null,bool onlineOnly=false)=>
            master!=null&&Owned(master).Any(a=>{if(a==exclude)return false;var info=Puppets227.Profile(a);return info!=null&&info.tier==PuppetTier227.SixPaths&&info.path==path&&(!onlineOnly||info.online);});
        public GameComponent_Puppets227(Game game){lostVessels=new ThingOwner<Thing>(this,false,LookMode.Deep);}
        public IThingHolder ParentHolder=>null;
        public ThingOwner GetDirectlyHeldThings()=>lostVessels;
        public void GetChildHolders(List<IThingHolder> children)=>ThingOwnerUtility.AppendThingHoldersFromThings(children,lostVessels);
        public static GameComponent_Puppets227 Current=>NinjaMapComponents225.Get<GameComponent_Puppets227>(Verse.Current.Game);
        readonly HashSet<Pawn> masters=new HashSet<Pawn>();
        public void Register(Pawn p){if(p!=null&&!puppets.Contains(p))puppets.Add(p);var m=Puppets227.Profile(p)?.master;if(m!=null)masters.Add(m);}
        internal bool IsStored(Thing_PuppetVessel227 vessel) => vessel != null && lostVessels.Contains(vessel);

        internal bool StoreBound(Thing_PuppetVessel227 vessel)
        {
            if (vessel == null || vessel.Broken || vessel.Destroyed || vessel.Puppet == null) return false;
            if (IsStored(vessel)) return true;
            Map map = vessel.Map;
            IntVec3 cell = vessel.Position;
            if (vessel.Spawned) vessel.DeSpawn();
            else if (vessel.holdingOwner != null)
                return vessel.holdingOwner.TryTransferToContainer(vessel, lostVessels);
            if (lostVessels.TryAdd(vessel, false)) return true;
            if (map != null) GenSpawn.Spawn(vessel, cell, map);
            return false;
        }

        private bool MakePhysical(Thing_PuppetVessel227 vessel, Pawn master)
        {
            if (!IsStored(vessel)) return true;
            if (master?.Spawned == true &&
                lostVessels.TryDrop(vessel, master.Position, master.Map, ThingPlaceMode.Near, out _)) return true;
            return master?.inventory != null && lostVessels.TryTransferToContainer(vessel, master.inventory.innerContainer);
        }

        private void HideExistingScroll(Pawn puppet)
        {
            var vessel = PuppetStorage227.Vessel(puppet);
            if (vessel != null && !vessel.Broken &&
                (vessel.Spawned || vessel.ParentHolder is Pawn_InventoryTracker))
                StoreBound(vessel);
        }
        public void Secure(Thing vessel,Pawn owner,Map map,IntVec3 pos)
        {
            if(vessel.Spawned||vessel.holdingOwner!=null)return;
            if(owner?.inventory!=null&&owner.inventory.innerContainer.TryAdd(vessel,false))return;
            if(map!=null&&pos.InBounds(map)&&GenPlace.TryPlaceThing(vessel,pos,map,ThingPlaceMode.Near))return;
            if(!lostVessels.TryAdd(vessel,false))throw new InvalidOperationException("无法保存傀儡容器");
        }
        public IEnumerable<Pawn> Owned(Pawn p)=>puppets.Where(a=>a!=null&&!a.Destroyed&&Puppets227.Profile(a)?.master==p);
        internal void BeforeMasterLeaves(Pawn master, bool travelling)
        {
            if (!masters.Contains(master)) return;
            bool canPack = travelling && Puppets227.Qualified(master);
            Map origin = master.Map;
            foreach (Pawn puppet in Owned(master).ToArray())
            {
                if (!puppet.Spawned) continue;
                if (canPack && puppet.Map == origin && PuppetStorage227.PackForTravel(puppet)) continue;
                Puppets227.Shutdown(puppet, "主人离图");
            }
        }
        public bool Bind(Pawn p,Pawn master,out string reason)
        {
            reason="需要学会傀儡操控之术的殖民者";var d=Puppets227.Profile(p);if(d==null||!Puppets227.Qualified(master))return false;
            if(d.master!=null&&d.master!=master){reason="请先解除原主人的绑定";return false;}
            if(d.tier==PuppetTier227.SixPaths)
            {
                if(!Puppets227.HasRinnegan(master)){reason="六道傀儡需要轮回眼";return false;}
                if(HasSixPath(master,d.path,p)){reason="已绑定同类型六道傀儡（"+Puppets227.PathName(d.path)+"），每种六道只能操控一个";return false;}
                if(Owned(master).Count(a=>a!=p&&Puppets227.Profile(a).tier==PuppetTier227.SixPaths)>=6){reason="六道契约席位已满（6/6）";return false;}
            }
            var vessel = PuppetStorage227.Vessel(p);
            if (vessel != null && !vessel.Broken && !StoreBound(vessel))
            {
                reason = "无法保存绑定卷轴";
                return false;
            }
            d.master=master;Register(p);if(Puppets227.Operator(master)==null)master.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_Puppeteer227"));
            if(d.tier==PuppetTier227.SixPaths)Sync(p);reason=null;return true;
        }
        public bool TryUnbind(Pawn p, out string reason)
        {
            var data = Puppets227.Profile(p);
            Pawn master = data?.master;
            reason = "傀儡未绑定";
            if (master == null) return false;
            if (p.Spawned && !PuppetStorage227.Recall(p, out reason)) return false;
            var vessel = PuppetStorage227.Vessel(p);
            if (vessel == null || !MakePhysical(vessel, master))
            {
                reason = "傀儡师附近没有可放下卷轴的位置";
                return false;
            }
            vessel.autoReleaseAfterTravel = false;
            vessel.resumeControlAfterTravel = false;
            data.wanted = false;
            Puppets227.Shutdown(p, "未绑定");
            data.master = null;
            RemoveMirrors(p);
            reason = null;
            return true;
        }

        public void Unbind(Pawn p) => TryUnbind(p, out _);
        public bool Activate(Pawn p,out string reason)
        {
            reason = "傀儡尚未释放";
            if (p?.Spawned != true || !CanActivateAt(p, p.Map, p.Position, out reason)) return false;
            var d = Puppets227.Profile(p);
            d.wanted=true;d.pullAttempted230=false;d.activatedAt=Find.TickManager.TicksGame;Puppets227.Online(p);if(d.tier==PuppetTier227.SixPaths)Sync(p);reason=null;return true;
        }
        internal bool CanActivateAt(Pawn p, Map map, IntVec3 position, out string reason)
        {
            var d=Puppets227.Profile(p);reason="傀儡尚未释放";if(d==null||d.pendingBreak)return false;
            if(!Puppets227.Ready(d.master)){reason="主人失去操控资格或无法行动";return false;}
            if(!Puppets227.TierAllowed(d.master,d.tier)){reason=d.tier==PuppetTier227.Intermediate?"中级傀儡需要傀儡术7级":"高级傀儡需要傀儡术14级";return false;}
            if(!Puppets227.InRange(d.master,position,map,d.tier)){reason="超出操控范围";return false;}
            int taken=Owned(d.master).Where(a=>a!=p&&Puppets227.Profile(a).online).Sum(a=>Puppets227.Cost(Puppets227.Profile(a).tier));
            if(d.tier!=PuppetTier227.SixPaths&&taken+Puppets227.Cost(d.tier)>(Puppets227.Operator(d.master)?.Capacity??6)){reason="普通傀儡容量不足";return false;}
            if(d.tier==PuppetTier227.SixPaths)
            {
                if(!Puppets227.HasRinnegan(d.master)){reason="失去轮回眼";return false;}
                if(HasSixPath(d.master,d.path,p,onlineOnly:true)){reason="同类型六道傀儡（"+Puppets227.PathName(d.path)+"）已激活，每种六道只能操控一个";return false;}
            }
            reason = null;
            return true;
        }
        public void Stop(Pawn p){var d=Puppets227.Profile(p);if(d!=null){d.wanted=false;Puppets227.Shutdown(p,"手动关机");}}
        public void MasterChanged(Pawn master)
        {if(master==null||!masters.Contains(master))return;foreach(var p in puppets)if(Puppets227.Profile(p)?.master==master&&(!Puppets227.Ready(master)||Puppets227.Profile(p).tier==PuppetTier227.SixPaths&&!Puppets227.HasRinnegan(master)))Puppets227.Shutdown(p,"主人断连");}
        public override void ExposeData(){base.ExposeData();Scribe_Collections.Look(ref puppets,"puppets227",LookMode.Reference);Scribe_Deep.Look(ref lostVessels,"recoverablePuppetVessels227",this);if(Scribe.mode==LoadSaveMode.PostLoadInit){lostVessels??=new ThingOwner<Thing>(this,false,LookMode.Deep);puppets??=new List<Pawn>();puppets.RemoveAll(p=>p==null||p.Destroyed);foreach(var p in puppets){Puppets227.EnsureDrawComp(p);var m=Puppets227.Profile(p)?.master;if(m!=null)masters.Add(m);}}}
        public override void LoadedGame(){base.LoadedGame();LongEventHandler.ExecuteWhenFinished(()=>{foreach(var p in puppets.ToArray())if(p!=null&&!p.Destroyed){PuppetBehaviour228.Normalize(p);if(Puppets227.Profile(p)?.master!=null)HideExistingScroll(p);}});}
        public override void GameComponentTick()
        {
            if(puppets.Count==0)return;int now=Find.TickManager.TicksGame;used.Clear();six.Clear();sixPathMask.Clear();
            // 列表按注册顺序分配容量，确定性地保留先激活的单位，无地图扫描。
            for(int i=puppets.Count-1;i>=0;i--)if(puppets[i]==null||puppets[i].Destroyed||Puppets227.Profile(puppets[i])==null)puppets.RemoveAt(i);
            for(int i=0;i<puppets.Count;i++)
            {
                Pawn p=puppets[i];var d=Puppets227.Profile(p);if(d.pendingBreak){Break(p);continue;}
                if (!p.Spawned)
                {
                    d.online = false;
                    // Wait for the arrival routine to finish, including caravan inventory unloading.
                    if (d.master != null && p.IsHashIntervalTick(60))
                    {
                        HideExistingScroll(p);
                        if (d.master.Spawned) PuppetStorage227.ReleaseAfterTravel(p);
                    }
                    continue;
                }
                if(!d.wanted){Puppets227.Shutdown(p,"未激活");continue;}
                Pawn owner=d.master;
                if(!Puppets227.Ready(owner)){Puppets227.Shutdown(p,"主人断连");continue;}
                if(!Puppets227.TierAllowed(owner,d.tier)){Puppets227.Shutdown(p,"操控等级不足");continue;}
                if(d.tier==PuppetTier227.SixPaths)
                {
                    six.TryGetValue(owner,out int n);sixPathMask.TryGetValue(owner,out int mask);int bit=1<<(int)d.path;
                    if(!Puppets227.HasRinnegan(owner)||n>=6){Puppets227.Shutdown(p,"六道席位或轮回眼失效");continue;}
                    if((mask&bit)!=0){Puppets227.Shutdown(p,"同类型六道傀儡（"+Puppets227.PathName(d.path)+"）只能同时操控一个");continue;}
                    six[owner]=n+1;sixPathMask[owner]=mask|bit;
                }
                else{used.TryGetValue(owner,out int n);if(n+Puppets227.Cost(d.tier)>(Puppets227.Operator(owner)?.Capacity??6)){Puppets227.Shutdown(p,"容量超限");continue;}used[owner]=n+Puppets227.Cost(d.tier);}
                if(!Puppets227.InRange(owner,p.Position,p.Map,d.tier))
                {
                    if(!PuppetChanges230.TryPull(p)){Puppets227.Shutdown(p,"超出操控范围，无法安全拉回");continue;}
                }
                else d.pullAttempted230=false;
                if(!d.online)Puppets227.Online(p);
                if(d.tier==PuppetTier227.SixPaths)
                {
                    if(now>=d.nextSync){Sync(p);d.nextSync=now+250;}
                    PuppetSixCombat240.Tick(p);
                }
                else PuppetBehaviour228.FollowMaster(p,now);
                if(now%250==0)Puppets227.Operator(owner)?.Earn(Puppets227.Config.experiencePerDay*250f/60000f);
            }
        }
        public void Sync(Pawn puppet)
        {
            var d=Puppets227.Profile(puppet);Pawn master=d?.master;if(d?.tier!=PuppetTier227.SixPaths||master==null)return;
            if(puppet.skills!=null&&master.skills!=null)foreach(var source in master.skills.skills)
            {var dest=puppet.skills.GetSkill(source.def);dest.levelInt=source.levelInt;dest.passion=source.passion;dest.xpSinceLastLevel=source.xpSinceLastLevel;dest.xpSinceMidnight=source.xpSinceMidnight;}
            if(puppet.story?.traits!=null&&master.story?.traits!=null)
            {
                var wanted=master.story.traits.allTraits;
                if(!wanted.All(t=>puppet.story.traits.HasTrait(t.def,t.Degree))||puppet.story.traits.allTraits.Count!=wanted.Count)
                {foreach(var t in puppet.story.traits.allTraits.ToList())puppet.story.traits.RemoveTrait(t);foreach(var t in wanted)puppet.story.traits.GainTrait(new Trait(t.def,t.Degree));}
            }
            // 黑棒传输的查克拉性质来自主人，不重新掷骰，也不受尸体生前“无查克拉”的随机天赋阻断。
            var affinity=ChakraAffinityUtility.Ensure(puppet);if(affinity!=null){affinity.CopyFrom(ChakraAffinityUtility.Ensure(master));affinity.noChakra=false;affinity.initialized=true;}
            ChakraUtility.Ensure(puppet);ChakraUtility.Comp(puppet)?.CopyPuppetKnowledge227(ChakraUtility.Comp(master));
            var receiver=DefDatabase<HediffDef>.GetNamed("NS_SixPathsReceiver227");if(!puppet.health.hediffSet.HasHediff(receiver))puppet.health.AddHediff(receiver);
            var wantedAbilities=new HashSet<AbilityDef>((master.abilities?.AllAbilitiesForReading??Enumerable.Empty<Ability>()).Where(a=>a.def.defName!="NS_PuppetControl227").Select(a=>a.def));
            string path=d.path==PuppetPath227.Deva?"SC_ShriRaTensei":d.path==PuppetPath227.Asura?"NS_PuppetAsura227":d.path==PuppetPath227.Human?"SC_NingendoSoulExtract":d.path==PuppetPath227.Animal?"NS_PuppetAnimal227":d.path==PuppetPath227.Preta?"NS_PuppetPreta227":"NS_PuppetNaraka227";
            var pathDef=DefDatabase<AbilityDef>.GetNamedSilentFail(path);if(pathDef!=null)wantedAbilities.Add(pathDef);
            foreach(var def in d.mirrored.ToList())if(!wantedAbilities.Contains(def)){puppet.abilities.RemoveAbility(def);d.mirrored.Remove(def);}
            foreach(var def in wantedAbilities)if(puppet.abilities.GetAbility(def)==null){puppet.abilities.GainAbility(def);d.mirrored.Add(def);}
            SixOcularSync?.Invoke(puppet);
        }
        public static Action<Pawn> SixOcularSync;
        void RemoveMirrors(Pawn p){var d=Puppets227.Profile(p);foreach(var def in d.mirrored)p.abilities?.RemoveAbility(def);d.mirrored.Clear();var h=p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_SixPathsReceiver227"));if(h!=null)p.health.RemoveHediff(h);}
        public void Break(Pawn p)
        {
            var d=Puppets227.Profile(p);if(d==null||d.packing||p.Destroyed)return;d.packing=true;
            Map map=p.MapHeld;IntVec3 pos=p.PositionHeld;
            try
            {
                var vessel=(Thing_PuppetVessel227)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_BrokenPuppet"),d.material??ThingDefOf.Steel);
                d.wanted=false;Puppets227.Shutdown(p,"损坏");
                if(p.carryTracker?.CarriedThing!=null&&p.Spawned)p.carryTracker.TryDropCarriedThing(p.Position,ThingPlaceMode.Near,out _);
                if(p.Spawned)p.DeSpawn();else p.holdingOwner?.Remove(p);
                if(!vessel.Hold(p))throw new InvalidOperationException("损坏件无法收纳原傀儡");d.pendingBreak=false;
                if(map!=null&&pos.InBounds(map))GenPlace.TryPlaceThing(vessel,pos,map,ThingPlaceMode.Near);
                Secure(vessel,d.master,map,pos);
            }
            finally{d.packing=false;}
        }
        ThingOwner<Thing> lostVessels;
    }
    /// <summary>只附加在傀儡实例上的无Tick绘制代理；数据由Hediff持有，因此原种族/服装不被全局改写。</summary>
    public sealed class CompPuppetLink:ThingComp
    {
        static Material thread;
        public override void PostDraw()
        {
            base.PostDraw();var pawn=parent as Pawn;var d=Puppets227.Profile(pawn);if(d==null||!pawn.Spawned)return;
            if(d.tier==PuppetTier227.SixPaths)return;
            if(!d.online||d.master?.Spawned!=true||d.master.Map!=pawn.Map)return;
            thread??=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.MoteGlow,new Color(.32f,.82f,1f,.55f));Vector3 a=d.master.DrawPos,b=pawn.DrawPos;a.y=b.y=AltitudeLayer.MoteOverhead.AltitudeFor();Vector3 last=a;
            float time=Find.TickManager.TicksGame*.08f;
            for(int i=1;i<=4;i++){float t=i/4f;Vector3 next=Vector3.Lerp(a,b,t);next.z+=Mathf.Sin(time+i)*.07f*Mathf.Sin(t*Mathf.PI);GenDraw.DrawLineBetween(last,next,thread,.018f);last=next;}
        }
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var p=parent as Pawn;var d=Puppets227.Profile(p);if(d==null)yield break;
            yield return new Command_Action{icon=PuppetBehaviour228.Icon(d.online?"Stop":"Activate"),defaultLabel=d.online?"傀儡关机":"激活傀儡",action=()=>{if(d.online)GameComponent_Puppets227.Current.Stop(p);else if(!GameComponent_Puppets227.Current.Activate(p,out var why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);}};
            yield return new Command_Action{icon=PuppetBehaviour228.Icon("Recall"),defaultLabel="封存入卷轴",action=()=>{if(!PuppetStorage227.Recall(p,out var why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);}};
            yield return new Command_Action{icon=PuppetBehaviour228.Icon("Control"),defaultLabel="傀儡控制",action=()=>Puppets227.Open(d.master)};
        }
    }
}
