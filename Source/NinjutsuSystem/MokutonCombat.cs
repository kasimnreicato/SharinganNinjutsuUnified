using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class CompProperties_MokutonArt : CompProperties_AbilityEffect
    {public CompProperties_MokutonArt(){compClass=typeof(CompAbilityEffect_MokutonArt);}}
    public sealed class CompAbilityEffect_MokutonArt : CompAbilityEffect
    {
        public WoodArtDef Art=>Mokuton.Art(parent.def.defName);
        public override bool GizmoDisabled(out string reason)=>!MokutonCosts.Ready(parent.pawn,parent.def.defName,out reason);
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)
        {
            if(parent.pawn?.Spawned!=true||!target.Cell.InBounds(parent.pawn.Map))return false;
            if(Art.art==WoodArt.BeastSuppress&&!WoodAdvanced.HasBeast(target.Pawn))return false;
            if(Art.art==WoodArt.DomeWall||Art.art==WoodArt.MaskShield||Art.art==WoodArt.GreatForest||WoodAdvanced.LocationArt(Art.art)||WoodCreationUI.Deferred(Art.art)||WoodLife.LocationArt(Art.art))return true;
            return target.Pawn?.Spawned==true&&!target.Pawn.Dead&&target.Pawn!=parent.pawn&&target.Pawn.Map==parent.pawn.Map;
        }
        public override bool AICanTargetNow(LocalTargetInfo target)=>!Art.lifeArt&&Valid(target)&&MokutonCosts.Ready(parent.pawn,parent.def.defName,out _);
        public override bool CanApplyOn(LocalTargetInfo target,LocalTargetInfo dest)=>Valid(target);
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            if(!Valid(target,true))return;
            if(WoodLife.Special(parent,Art,target))return;
            if(WoodCreationUI.Deferred(Art.art)){WoodCreationUI.Open(parent);return;}
            var made=new List<Thing>();bool success=MokutonCosts.Commit(parent.pawn,parent.def.defName,
                ()=>WoodCombat.Cast(parent.pawn,Art,target,made),()=>{foreach(var thing in made.ToArray())if(thing!=null&&!thing.Destroyed)thing.Destroy(DestroyMode.Vanish);},out string reason);
            if(!success){parent.ResetCooldown();Messages.Message(reason,parent.pawn,MessageTypeDefOf.RejectInput,false);return;}
            if(Art.art==WoodArt.RegrowForest)
                WoodVisuals.Sites(parent.pawn.Map,made.Select(t=>t.Position).ToArray(),WoodMotion.Growth,.92f);
            base.Apply(target,dest);
        }
        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            if(parent.pawn?.Spawned!=true||!target.Cell.InBounds(parent.pawn.Map))return;
            var plan=WoodCombat.Plan(parent.pawn,Art,target);
            if(plan.Count>0)GenDraw.DrawFieldEdges(plan,plan.All(c=>WoodCombat.Free(c,parent.pawn.Map))?Color.green:Color.red);
            else GenDraw.DrawRadiusRing(target.Cell,Mathf.Max(1,Art.radius));
        }
        public override string ExtraTooltipPart()=>MokutonProgression.Detail(parent.pawn,Art);
    }
    public static class WoodCombat
    {
        public static bool Free(IntVec3 cell,Map map,bool allowPawn=false)=>cell.InBounds(map)&&cell.Standable(map)&&
            !cell.GetThingList(map).Any(t=>t.def.category==ThingCategory.Building||t.def.category==ThingCategory.Item||t is Plant||!allowPawn&&t is Pawn);
        public static IntVec3 RootCell(IntVec3 near,Map map)=>GenRadial.RadialCellsAround(near,1.9f,true).Where(c=>Free(c,map,true)).DefaultIfEmpty(IntVec3.Invalid).First();
        public static List<IntVec3> Plan(Pawn caster,WoodArtDef art,LocalTargetInfo target)
        {
            int level=Mokuton.Level(caster,art.defName);
            if(art.art==WoodArt.Cage||art.art==WoodArt.MaskShield)
            {
                IntVec3 center=art.art==WoodArt.MaskShield?caster.Position:target.Cell;int r=art.art==WoodArt.Cage&&target.Pawn?.BodySize>=5?2:1;
                var cells=new List<IntVec3>();for(int x=-r;x<=r;x++)for(int z=-r;z<=r;z++)if(Math.Abs(x)==r||Math.Abs(z)==r)cells.Add(center+new IntVec3(x,0,z));return cells;
            }
            if(art.art==WoodArt.DomeWall)
            {
                IntVec3 d=target.Cell-caster.Position;
                IntVec3 forward=Math.Abs(d.x)>Math.Abs(d.z)?new IntVec3(d.x>=0?1:-1,0,0):new IntVec3(0,0,d.z>=0?1:-1);
                var side=new IntVec3(forward.z,0,-forward.x);int half=1+(level-1)/2;var cells=new List<IntVec3>();
                for(int i=-half;i<=half;i++)cells.Add(caster.Position+forward*2+side*i);
                cells.Add(caster.Position+forward+side*half);cells.Add(caster.Position+forward-side*half);return cells.Distinct().ToList();
            }
            return new List<IntVec3>();
        }
        public static bool Cast(Pawn caster,WoodArtDef art,LocalTargetInfo target,List<Thing> made)
        {
            int level=Mokuton.Level(caster,art.defName);
            if(art.art==WoodArt.DomeWall||art.art==WoodArt.Cage||art.art==WoodArt.MaskShield)
            {
                var plan=Plan(caster,art,target);if(plan.Count==0||!plan.All(c=>Free(c,caster.Map)))return false;
                CompWoodConstruct root=null;
                foreach(var cell in plan)
                {
                    Pawn bound=root==null?(art.art==WoodArt.Cage?target.Pawn:art.art==WoodArt.MaskShield?caster:null):null;
                    var thing=MokutonEntities.Spawn(caster,art.defName,art.art==WoodArt.MaskShield?"NS_WoodMaskBarrier":"NS_WoodBarrier",cell,bound,art.art==WoodArt.Cage&&root==null?WoodBindFlags.Movement:WoodBindFlags.None);
                    if(thing==null)return false;
                    made.Add(thing);
                    var panel=thing.TryGetComp<CompWoodConstruct>();
                    panel.aimCell=art.art==WoodArt.Cage?target.Cell:caster.Position;
                    if(root==null)root=panel;else root.AddChild(thing);
                }
                return true;
            }
            if(art.art==WoodArt.SilentBind||art.art==WoodArt.Burial||art.art==WoodArt.Hands)
            {
                Pawn pawn=target.Pawn;if(pawn==null)return false;var cell=RootCell(pawn.Position,caster.Map);if(!cell.IsValid)return false;
                var flags=WoodBindFlags.Movement;if(art.art!=WoodArt.SilentBind)flags|=WoodBindFlags.Attacks|WoodBindFlags.Chakra;
                string def=art.art==WoodArt.Burial?"NS_WoodBindingTree":art.art==WoodArt.Hands?"NS_WoodGiantHand":"NS_WoodRoot";
                var thing=MokutonEntities.Spawn(caster,art.defName,def,cell,pawn,flags);if(thing==null)return false;made.Add(thing);
                return true;
            }
            if(art.art==WoodArt.Cutting)
            {
                var shot=(Projectile_WoodSplinter)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_WoodSplinterProjectile"));
                shot.artId=art.defName;shot.skill=level;GenSpawn.Spawn(shot,caster.Position,caster.Map);made.Add(shot);
                shot.Launch(caster,caster.DrawPos,target,target,ProjectileHitFlags.All);return true;
            }
            if(art.art==WoodArt.GreatForest)
            {
                var pulse=MokutonEntities.Spawn(caster,art.defName,"NS_WoodAttackPulse",caster.Position,duration:90);if(pulse==null)return false;
                pulse.TryGetComp<CompWoodConstruct>().aimCell=target.Cell;made.Add(pulse);return true;
            }
            return WoodAdvanced.Cast(caster,art,target,made)||WoodLife.Cast(caster,art,target,made);
        }
        public static DamageWorker.DamageResult Hit(Pawn caster,Thing target,WoodArtDef art,int level,float damage)
        {
            if(target==null||target.Destroyed||target==caster||!NinjutsuDestruction.Allows(target))return new DamageWorker.DamageResult();
            float amount=damage*art.At(art.powerLevels,level)*Mokuton.Config.damage*NinjutsuBalance.S.damage*(SageModeUtility.Active(caster)?art.sageDamage:1f)*WoodAdvanced.SpecialMultiplier(target,art);
            using(NinjutsuAsh.Begin())return ShadowCloneNinjutsuSafety.Hit(target,new DamageInfo(DefDatabase<DamageDef>.GetNamed("NS_WoodPierce"),amount,.5f,-1f,caster));
        }
        private static void Cone(CompWoodConstruct comp)
        {
            if(comp.state!=WoodEntityState.Growing)return;comp.state=WoodEntityState.Attacking;
            var art=comp.Art;var map=comp.parent.Map;Vector3 direction=(comp.aimCell-comp.parent.Position).ToVector3();direction.y=0;if(direction.sqrMagnitude<.1f)direction=comp.caster.Rotation.FacingCell.ToVector3();direction.Normalize();
            float range=art.range*art.At(art.radiusLevels,comp.level),cos=Mathf.Cos(art.coneAngle*Mathf.Deg2Rad*.5f);var seen=new HashSet<Thing>();
            foreach(var cell in GenRadial.RadialCellsAround(comp.parent.Position,Mathf.Min(range,30),false))
            {
                if(!cell.InBounds(map))continue;Vector3 delta=(cell-comp.parent.Position).ToVector3();if(Vector3.Dot(delta.normalized,direction)<cos||!GenSight.LineOfSight(comp.parent.Position,cell,map,true))continue;
                foreach(var thing in cell.GetThingList(map).ToArray())
                {
                    if(!seen.Add(thing)||thing==comp.parent||thing==comp.caster||!(thing is Pawn)&&!thing.def.useHitPoints||thing.TryGetComp<CompWoodConstruct>()?.caster==comp.caster)continue;
                    Hit(comp.caster,thing,art,comp.level,art.damage);
                    if(thing is Pawn pawn&&!pawn.Dead&&pawn.Spawned)
                    {
                        IntVec3 away=pawn.Position-comp.parent.Position;var pushed=pawn.Position+new IntVec3(Math.Sign(away.x),0,Math.Sign(away.z));
                        if(pushed.InBounds(map)&&pushed.Walkable(map)&&pushed.GetFirstPawn(map)==null)NinjaKnockbackMovement.Move(pawn,pushed);
                        var rootCell=RootCell(pawn.Position,map);if(rootCell.IsValid)MokutonEntities.Spawn(comp.caster,art.defName,"NS_WoodRoot",rootCell,pawn,WoodBindFlags.Movement,duration:90+comp.level*15);
                    }
                }
            }
        }
        [StaticConstructorOnStartup]
        private static class Registration
        {
            static Registration()
            {
                MokutonEntityEffects.Register(WoodArt.GreatForest,Cone);
                MokutonEntityEffects.Register(WoodArt.Burial,c=>
                {
                    if(c.target==null||c.target.Dead)return;
                    Hit(c.caster,c.target,c.Art,c.level,c.Art.dotDamage);
                    if(c.target.Spawned)WoodVisuals.At(c.target.Map,WoodMotion.Break,c.target.Position,.46f);
                });
            }
        }
    }
}
