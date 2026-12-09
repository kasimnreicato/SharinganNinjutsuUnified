using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace NinjutsuSystem
{
    internal static class NinjutsuAbilitySound
    {
        internal static void PlayAtCaster(Pawn caster, string defName)
        {
            if (caster?.Spawned != true) return;
            DefDatabase<SoundDef>.GetNamedSilentFail(defName)
                ?.PlayOneShot(new TargetInfo(caster.Position, caster.Map));
        }
    }

    internal static class RasenshurikenSound
    {
        private static readonly int[] CastDurations = { 156, 177, 198, 219, 240 };
        private static readonly string[] CastDefs = {
            "NS_RasenshurikenCast260", "NS_RasenshurikenCast295",
            "NS_RasenshurikenCast330", "NS_RasenshurikenCast365",
            "NS_RasenshurikenCast400"
        };

        internal static void PlayCast(Pawn caster, int totalTicks)
        {
            if(NinjutsuStageAudio.Handles("NS_Rasenshuriken","charge"))return;
            int best = 0;
            for (int i = 1; i < CastDurations.Length; i++)
                if (Mathf.Abs(CastDurations[i] - totalTicks) < Mathf.Abs(CastDurations[best] - totalTicks))
                    best = i;
            Play(CastDefs[best], caster?.Position ?? IntVec3.Invalid, caster?.Map);
        }

        internal static void PlayLaunch(Pawn caster) =>
            LaunchStage(caster);
        private static void LaunchStage(Pawn caster)
        { if(NinjutsuStageAudio.Handles("NS_Rasenshuriken","release"))NinjutsuStageAudio.Release(caster,"NS_Rasenshuriken");else Play("NS_RasenshurikenLaunch",caster?.Position??IntVec3.Invalid,caster?.Map); }

        internal static void PlayImpact(IntVec3 cell, Map map) =>
            ImpactStage(cell,map);
        private static void ImpactStage(IntVec3 cell,Map map)
        { if(NinjutsuStageAudio.Handles("NS_Rasenshuriken","impact"))NinjutsuStageAudio.Impact(null,"NS_Rasenshuriken",cell,map);else Play("NS_RasenshurikenImpact5s",cell,map); }

        private static void Play(string defName, IntVec3 cell, Map map)
        {
            if (map == null || !cell.InBounds(map)) return;
            DefDatabase<SoundDef>.GetNamedSilentFail(defName)
                ?.PlayOneShot(new TargetInfo(cell, map));
        }
    }

    public class CompProperties_AdvancedNinjutsu:CompProperties_AbilityEffect
    {
        public float chakraCost; public string kind;
        public CompProperties_AdvancedNinjutsu(){compClass=typeof(CompAbilityEffect_AdvancedNinjutsu);}
    }

    public class CompAbilityEffect_AdvancedNinjutsu:CompAbilityEffect
    {
        public new CompProperties_AdvancedNinjutsu Props=>(CompProperties_AdvancedNinjutsu)props;
        public override bool GizmoDisabled(out string reason)
        {
            NinjutsuBalance.ConfigureCooldown(parent);
            if (FlyingRaijinComboRules.Sphere(parent.def.defName) && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(parent.pawn?.Map))?.Busy(parent.pawn) == true)
            { reason = NinjaLocalization.T("NRC_BusySphere"); return true; }
            if(Props.kind=="odamaRasengan"&&!RasenganMastery.Qualified(parent.pawn)){reason=NinjaLocalization.T("NS_OdamaRequiresMastery");return true;}
            if((Props.kind=="clone"||Props.kind=="multiClone") && ShadowCloneRules.HasDismissible(parent.pawn)) { reason=null; return false; }
            if(Props.kind=="clone"||Props.kind=="multiClone")
                return !ShadowCloneRules.CanRequest(parent.pawn,Props.kind=="multiClone",out reason);
            float adjusted=NatureUtility.Cost(parent.pawn,parent.def.defName,Props.chakraCost);float cost=adjusted*NinjutsuBalance.S.chakraCost;HediffComp_Chakra chakra=ChakraUtility.Comp(parent.pawn);
            if(chakra==null){reason=NinjutsuSystem.NinjaLocalization.T("NAR_EA5613245976");return true;}
            if(!ChakraUtility.CanPay(parent.pawn,adjusted)){reason=NinjutsuSystem.NinjaLocalization.T("NAR_9AB187352E29", chakra.chakra, cost);return true;}
            reason=null;return false;
        }
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            Pawn caster=parent.pawn;
            if(Props.kind=="clone"||Props.kind=="multiClone")
            {
                bool multiple=Props.kind=="multiClone";
                if(!ShadowCloneRules.CanRequest(caster,multiple,out string blocked))
                {if(caster?.Spawned==true)Messages.Message(blocked,caster,MessageTypeDefOf.RejectInput,false);return;}
                base.Apply(target,dest);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(caster.Map)).StartCast(caster,multiple);
                return;
            }
            if(Props.kind=="odamaRasengan"&&!RasenganMastery.Qualified(caster))return;
            if(!ElementalPressure.Spend(caster,parent.def.defName,NatureUtility.Cost(caster,parent.def.defName,Props.chakraCost)))return;base.Apply(target,dest);
            MapComponent_NinjutsuEffects fx=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(caster.Map));
            switch(Props.kind)
            {
                case "rasengan":
                case "odamaRasengan":
                    if(!NinjutsuStageAudio.Handles(parent.def.defName,"charge"))NinjutsuAbilitySound.PlayAtCaster(caster, "NS_RasenganSound");
                    RasenganMastery.Arm(caster,Props.kind=="odamaRasengan"); break;
                case "phoenix": {IntVec3 phoenixTarget=target.Cell;fx.StartDelayedCast(caster,parent.def.defName,120,()=>fx.StartPhoenixFire(caster,phoenixTarget));break;}
                case "greatFire": fx.StartGreatFireAnnihilation(caster,target.Cell); break;
                case "earthWall": EarthStyleUtility.CreateWall(caster,target.Cell); break;
                case "earthBullet": fx.StartEarthBullets(caster,target.Cell); break;
                case "rasenshuriken": fx.StartRasenshurikenCharge(caster,target); break;
            }
            ChakraUtility.Comp(caster)?.RecordUse(parent.def.defName);
        }
        public override string ExtraTooltipPart()
        {
            if(Props.kind!="clone"&&Props.kind!="multiClone")return base.ExtraTooltipPart();
            bool multiple=Props.kind=="multiClone";
            int count=ShadowCloneRules.Count(ChakraUtility.Comp(parent.pawn)?.chakra??0f,multiple);
            return NinjutsuSystem.NinjaLocalization.T("NAR_5BD11F5E846D", count, (multiple?15:5), (multiple?20:30));
        }
    }

    internal static class AdvancedProjectileUtility
    {
        internal static void Launch(Pawn caster,LocalTargetInfo target,string defName)
        {
            ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail(defName);if(def==null)return;
            Projectile p=(Projectile)GenSpawn.Spawn(ThingMaker.MakeThing(def),caster.Position,caster.Map);
            if(p is BeastNinjutsuProjectile shot)shot.snapshot=BeastNinjutsuBoost.Capture(caster,BeastNinjutsuProjectile.Ability(defName));
            p.Launch(caster,caster.DrawPos,target,target,ProjectileHitFlags.IntendedTarget);NinjutsuStageAudio.ProjectileFlight(p);
        }
    }

    public class Projectile_PhoenixFire:BeastNinjutsuProjectile
    {
        protected override void Tick()
        {
            base.Tick();if(!Spawned||Find.TickManager.TicksGame%2!=thingIDNumber%2)return;
            SharedFireVisuals.Glow(DrawPos,Map,1.15f);
        }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            if (!ElementalPressure.ProjectileStep(this)) return;
            Map map=Map;IntVec3 cell=Position;Thing launcher=this.Launcher;base.Impact(hitThing,blockedByShield);
            if(map==null||!cell.InBounds(map))return;
            Pawn p=launcher as Pawn;HediffDef wetDef=DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet");
            float damage=16f*NinjutsuBalance.S.damage*(p==null?1f:NatureUtility.Power(p,ChakraNature.Fire)*MasteryUtility.PowerFactor(p,"NS_PhoenixFire"));
            HashSet<Thing> hit=new HashSet<Thing>();
            foreach(IntVec3 nearby in GenRadial.RadialCellsAround(cell,NinjutsuGrowth.EffectRadius(p,"NS_PhoenixFire",1.45f),true))
            {
                if(!nearby.InBounds(map))continue;
                SharedFireVisuals.Glow(nearby.ToVector3Shifted(),map,1.05f);
                NinjutsuGroundFire.TryIgniteNative(nearby,map,launcher,.7f);
                foreach(Thing thing in nearby.GetThingList(map).ToList())
                {
                    if(thing==launcher||(!(thing is Pawn)&&!thing.def.useHitPoints)||!hit.Add(thing))continue;
                    float wet=wetDef!=null&&thing is Pawn wp&&wp.health.hediffSet.HasHediff(wetDef)?.7f:1f;
                    NatureCombat.Hit(thing,new DamageInfo(DamageDefOf.Flame,damage*wet,1f,-1f,launcher),ChakraNature.Fire,thingIDNumber);
                }
            }
        }
    }
    public class Projectile_EarthBullet:BeastNinjutsuProjectile
    {
        internal const float ImpactDamage = 5f;
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        {
            if(!EarthPresentation.Enabled){base.DrawAt(drawLoc,flip);return;}
            float rise=GenMath.InverseParabola(DistanceCoveredFractionArc)*.72f;
            EarthPresentation.Shadow(drawLoc,.35f,.43f);
            drawLoc.z+=rise;
            int age=Find.TickManager.TicksGame;
            EarthPresentation.Rock(drawLoc,.79f,.68f,age*19f+thingIDNumber*13f,
                EarthPresentation.Surface(Map,Position));
        }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            if (!ElementalPressure.ProjectileStep(this)) return;
            bool solid=NinjutsuWalls204.Blocks(hitThing);
            Vector3 forward=ExactRotation*Vector3.forward;
            Map map=Map;IntVec3 cell=Position;Thing launcher=this.Launcher;base.Impact(hitThing,blockedByShield);
            if(map==null||!cell.InBounds(map))return;
            Vector3 contact=cell.ToVector3Shifted()-(solid?forward*.52f:Vector3.zero);
            EarthPresentation.Burst(map,contact,1.2f,thingIDNumber,solid?-forward:forward,oneSided:solid);
            Pawn p=launcher as Pawn;float damage=ImpactDamage*NinjutsuBalance.S.damage*(p==null?1f:NatureUtility.Power(p,ChakraNature.Earth)*MasteryUtility.PowerFactor(p,"NS_EarthBullet"));
            HashSet<Thing> hit=new HashSet<Thing>();
            foreach(IntVec3 nearby in GenRadial.RadialCellsAround(cell,NinjutsuGrowth.EffectRadius(p,"NS_EarthBullet",1.45f),true))
            {
                if(!nearby.InBounds(map))continue;
                if(solid&&Vector3.Dot((nearby-cell).ToVector3(),forward)>.20f)continue;
                if(!EarthPresentation.Enabled)FleckMaker.ThrowDustPuff(nearby.ToVector3Shifted(),map,1.5f);
                foreach(Thing thing in nearby.GetThingList(map).ToList())
                    if(thing!=launcher&&(thing is Pawn||thing.def.useHitPoints)&&hit.Add(thing))NatureCombat.Hit(thing,new DamageInfo(DamageDefOf.Blunt,damage,.25f,-1f,launcher),ChakraNature.Earth,thingIDNumber);
            }
        }
    }
    public class Projectile_Rasenshuriken:BeastNinjutsuProjectile
    {
        private int spinTicks;
        public float SpinAngle => spinTicks * 24f;
        protected override void Tick() { spinTicks++; base.Tick(); }
        protected override void DrawAt(Vector3 drawLoc, bool flip=false)
        {
            RasenshurikenPresentation169.Flight(drawLoc, ExactRotation * Vector3.forward, SpinAngle);
        }
        public override void ExposeData() { base.ExposeData(); Scribe_Values.Look(ref spinTicks, "rasenshurikenSpinTicks"); }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            if (!ElementalPressure.ProjectileStep(this)) return;
            Map map=Map;IntVec3 cell=Position;Pawn launcher=this.Launcher as Pawn;base.Impact(hitThing,blockedByShield);
            if(map==null)return;ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail("NS_RasenshurikenField");
            if(def!=null){RasenshurikenField field=(RasenshurikenField)GenSpawn.Spawn(ThingMaker.MakeThing(def),cell,map);field.damageScale=wallDamageScale;field.SetLauncher(launcher);RasenshurikenSound.PlayImpact(cell,map);}
        }
    }

    public class RasenshurikenField:Thing
    {
        public float damageScale=1f;
        private int age;private Pawn launcher;private NinjutsuCastSnapshot snapshot;
        public float Radius { get { using(BeastNinjutsuBoost.Enter(launcher,"NS_Rasenshuriken",snapshot))return NinjutsuGrowth.EffectRadius(launcher,"NS_Rasenshuriken",6f); } }
        public void SetLauncher(Pawn pawn){launcher=pawn;snapshot=BeastNinjutsuBoost.Capture(pawn,"NS_Rasenshuriken");}
        protected override void Tick()
        {
            using var boostScope=BeastNinjutsuBoost.Enter(launcher,"NS_Rasenshuriken",snapshot);
            base.Tick();age++;
            if(age%6==0)Rotation=Rotation.Rotated(RotationDirection.Clockwise);
            if(age%15==0)
            {
                float radius=Radius;
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(Position, radius, true))
                    if (cell.InBounds(Map)) ElementalPressure.Wind(launcher, cell, Map);
                foreach(Pawn p in Map.mapPawns.AllPawnsSpawned.Where(x=>x!=launcher&&x.Position.DistanceTo(Position)<=radius).ToList())
                {
                    if (ShadowCloneNinjutsuSafety.Protects(launcher, p)) continue;
                    if(!NatureCombat.Hit(p,new DamageInfo(DamageDefOf.Cut,10f*damageScale*NinjutsuBalance.S.damage*NatureUtility.Power(launcher,ChakraNature.Wind)*MasteryUtility.PowerFactor(launcher,"NS_Rasenshuriken"),18f,-1f,launcher),ChakraNature.Wind,thingIDNumber)||p.Dead||!p.Spawned)continue;
                    Vector3 pull=(Position-p.Position).ToVector3().normalized;IntVec3 next=p.Position+new IntVec3(Math.Sign(pull.x),0,Math.Sign(pull.z));
                    if(next.InBounds(Map)&&next.Walkable(Map)&&next!=Position)NinjaKnockbackMovement.Move(p,next);
                }
                foreach(var building in GenRadial.RadialDistinctThingsAround(Position,Map,radius,true).OfType<Building>().Where(b=>b.def.useHitPoints).ToList())
                    NatureCombat.Hit(building,new DamageInfo(DamageDefOf.Cut,10f*damageScale*NinjutsuBalance.S.damage*NatureUtility.Power(launcher,ChakraNature.Wind)*MasteryUtility.PowerFactor(launcher,"NS_Rasenshuriken"),18f,-1f,launcher),ChakraNature.Wind,thingIDNumber);
            }
            if(age>=300)Destroy(DestroyMode.Vanish);
        }
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        {
            RasenshurikenPresentation169.Burst(drawLoc, Radius, age);
        }
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref damageScale,"wallDamageScale204",1f);Scribe_Values.Look(ref age,"age",0);Scribe_References.Look(ref launcher,"launcher");Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");}
    }

    public class RasenshurikenChargeVisual:Thing
    {
        private Pawn caster;private Vector3 offset;private float progress;private int visualTicks;
        public void Setup(Pawn pawn,Vector3 drawOffset){caster=pawn;offset=drawOffset;offset.y=.18f;}
        public void SetProgress(float value){progress=Mathf.Clamp01(value);}
        public override Vector3 DrawPos=>caster?.Spawned==true?caster.DrawPos+offset:base.DrawPos;
        protected override void Tick(){base.Tick();visualTicks++;if(caster?.Spawned!=true)Destroy(DestroyMode.Vanish);}
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        {
            float angle=visualTicks*6f;
            RasenshurikenPresentation169.Charge(DrawPos, progress, angle);
        }
        public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref caster,"caster");Scribe_Values.Look(ref offset,"offset");Scribe_Values.Look(ref progress,"chargeProgress");Scribe_Values.Look(ref visualTicks,"rasenshurikenVisualTicks");}
    }

    internal static class EarthStyleUtility
    {
        internal static void CreateWall(Pawn caster,IntVec3 center)
        {
            if(EarthPresentation.Enabled)
            {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(caster.Map)).BeginEarthWall(caster,center);
                return;
            }
            int level=NinjutsuCastLevel.Level(caster,"NS_EarthWall");
            float strength=ElementalPressure.Strength(caster,ChakraNature.Earth);
            foreach(IntVec3 cell in EarthWallGeometry.CellsForLevel(caster.Position,center,level))
                SpawnWallCell(caster.Map,caster,cell,strength);
        }
        internal static bool WallCellAvailable(Map map,IntVec3 cell) => cell.InBounds(map)&&cell.Walkable(map)&&
            cell.GetFirstBuilding(map)==null&&cell.GetFirstPawn(map)==null;
        internal static void SpawnWallCell(Map map,Pawn caster,IntVec3 cell,float strength)
        {
            if(!WallCellAvailable(map,cell))return;
            var wall=(Building_EarthStyleWall)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_EarthStyleWall"),ThingDefOf.BlocksGranite);
            wall.owner=caster;wall.strength=strength;
            GenSpawn.Spawn(wall,cell,map,WipeMode.Vanish);wall.HitPoints=wall.MaxHitPoints;
            if(EarthPresentation.Enabled)EarthPresentation.Burst(map,wall.DrawPos,.78f,wall.thingIDNumber,Vector3.zero);
            else FleckMaker.ThrowDustPuff(wall.DrawPos,map,1.2f);
        }
    }

    internal static class RasenshurikenUtility
    {
        internal static void DashAndRelease(Pawn caster,LocalTargetInfo target)
        {
            if(caster?.Map==null)return;IntVec3 center=target.Cell;
            IntVec3 landing=GenAdj.CellsAdjacent8Way(new TargetInfo(center,caster.Map)).Where(c=>c.InBounds(caster.Map)&&c.Walkable(caster.Map)&&c.GetFirstPawn(caster.Map)==null).OrderBy(c=>c.DistanceToSquared(caster.Position)).FirstOrDefault();
            if(!landing.IsValid){Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_D8A7F63F83D7"),caster,MessageTypeDefOf.RejectInput,false);return;}
            FleckMaker.ThrowSmoke(caster.DrawPos,caster.Map,1.8f);caster.pather.StopDead();caster.Position=landing;caster.Notify_Teleported(false,true);FleckMaker.ThrowDustPuff(caster.DrawPos,caster.Map,2.2f);
            ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail("NS_RasenshurikenField");if(def!=null){RasenshurikenField field=(RasenshurikenField)GenSpawn.Spawn(ThingMaker.MakeThing(def),center,caster.Map);field.SetLauncher(caster);}
        }
    }

    internal static class ShadowCloneUtility
    {
        private static readonly HashSet<int> dissipating = new HashSet<int>();
        internal static void CreateAndSplit(Pawn source)
        {
            if(source?.Spawned==true)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(source.Map)).Begin(source,false);
        }
        internal static void CreateMultipleAndSplit(Pawn source)
        {
            if (source?.Spawned != true) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(source.Map)).Begin(source, true);
        }
        internal static void Dissipate(Pawn clone,bool naturalExpiration)
        {
            if(clone==null||clone.Destroyed||!dissipating.Add(clone.thingIDNumber))return;
            try
            {
            HediffComp_ShadowClone comp=clone.health?.hediffSet?.hediffs.Select(h=>h.TryGetComp<HediffComp_ShadowClone>()).FirstOrDefault(c=>c!=null);
            comp?.SettleChakra(naturalExpiration);comp?.DestroyLinkedGear();comp?.ReleaseRealGear();
            if(WaterCloneUtility.IsWater(clone)) WaterCloneUtility.Splash(clone);
            else if(clone.Spawned){FleckMaker.ThrowSmoke(clone.DrawPos,clone.Map,2.2f);FleckMaker.ThrowDustPuff(clone.DrawPos,clone.Map,1.5f);}
            clone.Destroy(DestroyMode.Vanish);
            Find.ColonistBar?.MarkColonistsDirty();
            }
            finally { dissipating.Remove(clone.thingIDNumber); }
        }
        internal static Pawn Create(Pawn source, bool water = false, bool playSpawnSound = true, Pawn linkedChakraPayer = null)
        {
            if (source?.Spawned != true || CloneCreationRules.IsTemporaryClone(source) || TailedBeasts.IsUnique(source)) return null;
            IntVec3 spawnCell;
            if (water)
            { if (!WaterCloneUtility.FindSpawn(source, out spawnCell)) return null; }
            else if (source?.Faction == Faction.OfPlayer)
            {
                if (!ShadowCloneFormation.TryFindSpawnCell(source, out spawnCell)) return null;
            }
            else spawnCell = CellFinder.RandomClosewalkCellNear(source.Position, source.Map, 2);
            PawnGenerationRequest request = new PawnGenerationRequest(source.kindDef, source.Faction,
                PawnGenerationContext.NonPlayer, source.Map.Tile, forceGenerateNewPawn: true,
                canGeneratePawnRelations: false, fixedBiologicalAge: source.ageTracker.AgeBiologicalYearsFloat,
                fixedChronologicalAge: source.ageTracker.AgeChronologicalYearsFloat);
            Pawn clone=PawnGenerator.GeneratePawn(request);
            if (clone == null) return null;
            ShadowCloneInheritance.Copy(source, clone);
            HediffDef marker=DefDatabase<HediffDef>.GetNamedSilentFail(water ? "NS_WaterCloneMarker" : "NS_ShadowCloneMarker");if(marker!=null){Hediff h=clone.health.AddHediff(marker);HediffComp_ShadowClone comp=h.TryGetComp<HediffComp_ShadowClone>();comp?.SetSource(source);comp?.SetChakraPayer(linkedChakraPayer);comp?.RegisterCurrentGear();}
            GenSpawn.Spawn(clone,spawnCell,source.Map);
            ChakraUtility.Ensure(clone);
            ShadowCloneCombatUtility.SyncDraftState(clone);
            ShadowCloneFormation.ScatterAfterSpawn(clone);
            Find.ColonistBar?.MarkColonistsDirty();
            if (water) WaterCloneUtility.Splash(clone);
            else if(playSpawnSound&&!NinjutsuStageAudio.Handles("NS_ShadowClone","release"))NinjutsuAbilitySound.PlayAtCaster(clone, "NS_ShadowClonePuff");
            return clone;
        }
    }

    public class HediffCompProperties_ShadowClone:HediffCompProperties
    { public HediffCompProperties_ShadowClone(){compClass=typeof(HediffComp_ShadowClone);} }
    public partial class HediffComp_ShadowClone:HediffComp,ICloneTrainingReturn
    {
        private int ticks;private List<Thing> linkedGear=new List<Thing>();private Pawn source;private bool chakraSettled;
        private Pawn linkedChakraPayer;
        private bool usesLinkedChakra;
        private bool disappearanceSoundPlayed;
        private bool originalGearRegistered;
        private CloneTrainingRecord training;
        public Pawn Source=>source;
        public void SetSource(Pawn pawn){source=pawn;CaptureCloak(pawn);training=training??CloneTrainingRecord.Capture(parent.pawn);}
        public void SettleTraining()=>training?.Settle(parent.pawn,source);
        public override void CompPostPostRemoved()
        {SettleTraining();base.CompPostPostRemoved();}
        internal void SetChakraPayer(Pawn pawn) { linkedChakraPayer = pawn; usesLinkedChakra = pawn != null; }
        public void PlayDisappearanceSound()
        {
            if (disappearanceSoundPlayed) return;
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned != true) return;
            disappearanceSoundPlayed = true;
            string audio=WaterCloneUtility.IsWater(pawn)?"NS_WaterClone":"NS_ShadowClone";
            if(NinjutsuStageAudio.Handles(audio,"end")){NinjutsuStageAudio.Finish(pawn,audio);return;}
            if (WaterCloneUtility.IsWater(pawn)) return;
            NinjutsuAbilitySound.PlayAtCaster(pawn, "NS_ShadowClonePuff");
        }
        public void SettleChakra(bool returnRemaining)
        {
            if(chakraSettled)return;chakraSettled=true;HediffComp_Chakra cloneChakra=ChakraUtility.Comp(parent.pawn);if(cloneChakra==null)return;
            float remaining=cloneChakra.chakra,naturalRemaining=cloneChakra.naturalEnergy;cloneChakra.chakra=0f;cloneChakra.naturalEnergy=0f;if(!returnRemaining)return;
            Pawn payer = usesLinkedChakra ? linkedChakraPayer : source;
            if (usesLinkedChakra && (payer == null || payer.Dead || payer.Destroyed)) return;
            HediffComp_Chakra sourceChakra=ChakraUtility.Comp(payer);if(sourceChakra!=null){sourceChakra.chakra=Mathf.Min(sourceChakra.Maximum,sourceChakra.chakra+Mathf.Max(0f,remaining));if(!usesLinkedChakra)sourceChakra.naturalEnergy=Mathf.Min(sourceChakra.NaturalEnergyMaximum,sourceChakra.naturalEnergy+Mathf.Max(0f,naturalRemaining));}
        }
        public void RegisterCurrentGear()
        {
            // Only gear manufactured for this clone is ephemeral. Later hauling,
            // trading or equipment orders must never turn real items into clone gear.
            Pawn pawn=parent.pawn;if(pawn==null||originalGearRegistered)return;
            originalGearRegistered=true;
            IEnumerable<Thing> gear=(pawn.equipment?.AllEquipmentListForReading??Enumerable.Empty<ThingWithComps>()).Cast<Thing>()
                .Concat((pawn.apparel?.WornApparel??new List<Apparel>()).Cast<Thing>());
            foreach(Thing thing in gear)if(thing!=null&&!linkedGear.Contains(thing))linkedGear.Add(thing);
        }
        public void DestroyLinkedGear()
        {
            foreach(Thing thing in linkedGear.ToList())if(thing!=null&&!thing.Destroyed)thing.Destroy(DestroyMode.Vanish);linkedGear.Clear();
        }
        public void ReleaseRealGear()
        {ReleaseRealGear(parent.pawn?.MapHeld,parent.pawn?.PositionHeld??IntVec3.Invalid);}
        internal void ReleaseRealGear(Map preferredMap,IntVec3 preferredCell)
        {
            Pawn pawn=parent.pawn;
            if(pawn==null)return;
            List<Thing> realGear=(pawn.equipment?.AllEquipmentListForReading??Enumerable.Empty<ThingWithComps>()).Cast<Thing>()
                .Concat((pawn.apparel?.WornApparel??new List<Apparel>()).Cast<Thing>())
                .Concat(pawn.inventory?.innerContainer?.Cast<Thing>()??Enumerable.Empty<Thing>())
                .Concat(pawn.carryTracker?.innerContainer?.Cast<Thing>()??Enumerable.Empty<Thing>()).ToList();
            Map dropMap=preferredMap??pawn.MapHeld??source?.MapHeld;
            IntVec3 dropCell=preferredMap!=null&&preferredCell.InBounds(preferredMap)?preferredCell:pawn.Spawned?pawn.Position:source?.PositionHeld??IntVec3.Invalid;
            foreach(Thing thing in realGear)
            {
                if(thing.Destroyed||thing.holdingOwner==null)continue;
                if(dropMap!=null&&dropCell.InBounds(dropMap))
                    thing.holdingOwner.TryDrop(thing,dropCell,dropMap,ThingPlaceMode.Near,out _);
                else if(source!=null&&!source.Destroyed&&source.inventory!=null)
                    thing.holdingOwner.TryTransferToContainer(thing,source.inventory.innerContainer,thing.stackCount);
            }
        }
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned != true || pawn.Dead || !pawn.IsHashIntervalTick(15)) return;
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra == null || chakra.chakra > .001f || ShadowCloneExhaustion.InFlight(pawn)) return;
            PlayDisappearanceSound();
            ShadowCloneUtility.Dissipate(pawn, false);
        }
        public override void CompExposeData()
        {
            base.CompExposeData();
            ExposeCloak();
            Scribe_Deep.Look(ref training,"cloneTrainingReturn");
            Scribe_Values.Look(ref ticks,"cloneTicks",0);Scribe_References.Look(ref source,"shadowCloneSource");
            Scribe_References.Look(ref linkedChakraPayer, "linkedChakraPayer241");
            Scribe_Values.Look(ref usesLinkedChakra, "usesLinkedChakra241");
            Scribe_Values.Look(ref chakraSettled,"shadowCloneChakraSettled",false);
            Scribe_Values.Look(ref disappearanceSoundPlayed,"shadowCloneDisappearanceSoundPlayed",false);
            Scribe_Values.Look(ref originalGearRegistered,"shadowCloneOriginalGearRegistered",false);
            Scribe_Collections.Look(ref linkedGear,"shadowCloneLinkedGear",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                // Existing clones start a fresh baseline; never guess which of
                // their pre-update points were inherited versus earned.
                training=training??CloneTrainingRecord.Capture(parent.pawn);
                linkedGear??=new List<Thing>();
                // Old builds never copied inventories, so resource/food references
                // in their legacy list are necessarily real items. Gear provenance
                // cannot be recovered reliably; preserve that legacy behavior.
                if(!originalGearRegistered) linkedGear.RemoveAll(t=>t==null||
                    (!(t is Apparel)&&t.def.equipmentType==EquipmentType.None));
                originalGearRegistered=true;
            }
        }
    }

    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class ShadowCloneDamagePatch
    {
        private static bool Prefix(Thing __instance,DamageInfo dinfo,ref DamageWorker.DamageResult __result)
        {
            Pawn pawn=__instance as Pawn;
            if (ShadowCloneNinjutsuSafety.TryProtectDamage(pawn, dinfo)) { __result = new DamageWorker.DamageResult(); return false; }
            // Shadow clones take ordinary injuries. The existing Kill hook
            // dissipates them when the health system determines a lethal hit.
            if(!WaterCloneUtility.IsWater(pawn)||dinfo.Amount<=0f)return true;
            __result=new DamageWorker.DamageResult();ShadowCloneUtility.Dissipate(pawn,false);return false;
        }
    }

    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    internal static class ShadowCloneDeathPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn __instance)
        {
            if (!ShadowCloneBarEntriesPatch.IsShadowClone(__instance)) return true;
            // Kill's vanilla side effects run before corpse creation. Skip the whole death path.
            ShadowCloneUtility.Dissipate(__instance, false);
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Destroy))]
    internal static class ShadowCloneDestroySoundPatch
    {
        private static void Prefix(Pawn __instance) => __instance.health?.hediffSet?.hediffs
            .Select(h => h.TryGetComp<HediffComp_ShadowClone>()).FirstOrDefault(c => c != null)?.PlayDisappearanceSound();
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack),"TryCastShot")]
    internal static class RasenganSingleAttackPatch
    {
        private static void Postfix(Verb_MeleeAttack __instance,bool __result)
        {
            if(!__result)return;Pawn pawn=__instance.CasterPawn;
            Hediff buff=RasenganMastery.Ready(pawn,true);bool big=buff!=null;
            if(buff==null)buff=RasenganMastery.Ready(pawn,false);
            if(buff==null)return;Thing target=__instance.CurrentTarget.Thing;
            if(target!=null&&!target.Destroyed&&target.Spawned&&pawn?.Map!=null&&target.Map==pawn.Map&&pawn.Position.AdjacentTo8WayOrInside(target.Position))
            {
                string id=big?"NS_OdamaRasengan":"NS_Rasengan";
                using var boostScope=BeastNinjutsuBoost.Enter(pawn,id,(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game))?.Charge(pawn,id));
                float visualScale=Mathf.Clamp(MasteryUtility.RangeFactor(pawn,id),.7f,4f);float power=MasteryUtility.PowerFactor(pawn,id);
                Vector3 center=target.DrawPos;IntVec3 impactCell=target.Position;Vector3 forward=(impactCell-pawn.Position).ToVector3().normalized;
                DamageWorker.DamageResult impact=ShadowCloneNinjutsuSafety.Hit(target,new DamageInfo(DamageDefOf.Blunt,(big?90f:45f)*power*NinjutsuBalance.S.damage,18f,-1f,pawn));
                RasenganImpactFeedback.Show(center,pawn.Map);NinjutsuStageAudio.Impact(pawn,id,impactCell,pawn.Map);NinjutsuStageAudio.Finish(pawn,id);
                if(big)OdamaRasenganImpact.Apply(pawn,impactCell,forward,target,90f*power*NinjutsuBalance.S.damage);
                if(impact.totalDamageDealt>0f&&target is Pawn victim&&victim.Spawned&&!victim.Dead&&victim.Map==pawn.Map&&!ShadowCloneNinjutsuSafety.Protects(pawn,victim))
                {
                    if(!big)FiveElementUtility.Push(victim,pawn.Position,1,pawn);
                    RasenganImpact205.Control(pawn,victim,big);
                }
                FleckDef air=DefDatabase<FleckDef>.GetNamedSilentFail("AirPuff"),dust=DefDatabase<FleckDef>.GetNamedSilentFail("DustPuffLong"),flash=DefDatabase<FleckDef>.GetNamedSilentFail("ExplosionFlash");
                if(air!=null)FleckMaker.Static(center,pawn.Map,air,2.8f*visualScale);if(flash!=null)FleckMaker.Static(center,pawn.Map,flash,1.1f*visualScale);
                for(int i=0;i<12;i++){Vector3 dir=Vector3Utility.HorizontalVectorFromAngle(i*30f);Vector3 pos=center+dir*Rand.Range(.4f,1.8f)*visualScale;if(dust!=null)FleckMaker.Static(pos,pawn.Map,dust,Rand.Range(.55f,1.15f));FleckMaker.ThrowDustPuff(pos,pawn.Map,Rand.Range(.7f,1.5f));}
            }
            pawn.health.RemoveHediff(buff);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game))?.ClearCharge(pawn);
        }
    }

    public partial class MapComponent_NinjutsuEffects
    {
        private readonly List<ScheduledShot> scheduledShots=new List<ScheduledShot>();
        private readonly List<RasenshurikenCharge> rasenshurikenCharges=new List<RasenshurikenCharge>();
        private readonly List<FastDash> fastDashes=new List<FastDash>();
        public void StartFastDash(Pawn caster,IntVec3 target,string kind,Thing targetThing=null){if(caster?.Spawned==true)fastDashes.Add(new FastDash{caster=caster,target=target,targetThing=targetThing,kind=kind,snapshot=BeastNinjutsuBoost.Capture(caster,kind=="chidori"?"NS_Chidori":"NS_Rasenshuriken")});}
        public void StartPhoenixFire(Pawn caster,IntVec3 target)
        {
            int count=10+Mathf.FloorToInt(4f*BeastNinjutsuBoost.Mastery(caster,"NS_PhoenixFire"));for(int i=0;i<count;i++){IntVec3 aim=target+GenRadial.RadialPattern[i%9];if(aim.InBounds(map))scheduledShots.Add(new ScheduledShot{caster=caster,target=aim,ticks=i*5,defName="NS_PhoenixFireProjectile",snapshot=BeastNinjutsuBoost.Capture(caster,"NS_PhoenixFire")});}
        }
        public void StartGreatFireAnnihilation(Pawn caster,IntVec3 target)
        {
            Vector3 direction=(target-caster.Position).ToVector3();direction.y=0f;if(direction.sqrMagnitude<.01f)return;direction.Normalize();
            float m=MasteryUtility.Value(caster,"NS_GreatFireAnnihilation"),power=NatureUtility.Power(caster,ChakraNature.Fire)*MasteryUtility.PowerFactor(caster,"NS_GreatFireAnnihilation");streams.Add(new FireStream{pressure=ElementalPressure.Strength(caster,ChakraNature.Fire),caster=caster,origin=caster.Position,direction=direction,maxDistance=Mathf.Min(NinjutsuRangeUtility.Current(caster,"NS_GreatFireAnnihilation"),caster.Position.DistanceTo(target)),mastery=1f,endHalfWidth=NinjutsuGrowth.EffectRadius(caster,"NS_GreatFireAnnihilation",9f),damage=24f*NinjutsuBalance.S.damage*power,igniteChance=.72f,speed=.38f,tail=11f});
        }
        public void StartEarthBullets(Pawn caster,IntVec3 target)
        {
            int count=7+Mathf.Clamp(NinjutsuCastLevel.Level(caster,"NS_EarthBullet"),1,8);
            NinjutsuCastSnapshot snapshot=BeastNinjutsuBoost.Capture(caster,"NS_EarthBullet");
            for(int i=0;i<count;i++){IntVec3 aim=target+GenRadial.RadialPattern[i%9];if(aim.InBounds(map))scheduledShots.Add(new ScheduledShot{caster=caster,target=aim,ticks=i*5,defName="NS_EarthBulletProjectile",snapshot=snapshot});}
        }
        public void StartRasenshurikenCharge(Pawn caster,LocalTargetInfo target)
        {
            if(caster?.Spawned!=true)return;caster.pather.StopDead();ThingDef visualDef=DefDatabase<ThingDef>.GetNamedSilentFail("NS_RasenshurikenChargeVisual");
            IntVec3 targetCell=target.Cell;
            Vector3 direction=(targetCell-caster.Position).ToVector3();direction.y=0f;if(direction.sqrMagnitude>.01f)direction.Normalize();
            RasenshurikenChargeVisual visual=null;if(visualDef!=null){visual=(RasenshurikenChargeVisual)GenSpawn.Spawn(ThingMaker.MakeThing(visualDef),caster.Position,caster.Map);visual.Setup(caster,new Vector3(.15f,0f,.85f));}
            int chargeTicks=Mathf.RoundToInt(240f*MasteryUtility.ChargeFactor(caster,"NS_Rasenshuriken"));NinjutsuCastFeedback.BeginCustom(caster,"NS_Rasenshuriken");RasenshurikenSound.PlayCast(caster,chargeTicks);rasenshurikenCharges.Add(new RasenshurikenCharge{caster=caster,target=targetCell,ticks=chargeTicks,totalTicks=chargeTicks,visual=visual,snapshot=BeastNinjutsuBoost.Capture(caster,"NS_Rasenshuriken")});
        }
        private void TickScheduledShots()
        {
            for(int i=scheduledShots.Count-1;i>=0;i--){ScheduledShot s=scheduledShots[i];if(--s.ticks>0)continue;using var boostScope=BeastNinjutsuBoost.Enter(s.caster,BeastNinjutsuProjectile.Ability(s.defName),s.snapshot);if(s.caster?.Spawned==true)AdvancedProjectileUtility.Launch(s.caster,new LocalTargetInfo(s.target),s.defName);scheduledShots.RemoveAt(i);}
            for(int i=rasenshurikenCharges.Count-1;i>=0;i--)
            {
                RasenshurikenCharge charge=rasenshurikenCharges[i];if(charge.caster?.Spawned!=true||NinjutsuCastState.Interrupted(charge.caster)){if(charge.visual?.Destroyed==false)charge.visual.Destroy();NinjutsuCastFeedback.EndCustom(charge.caster,true);rasenshurikenCharges.RemoveAt(i);continue;}
                using var boostScope=BeastNinjutsuBoost.Enter(charge.caster,"NS_Rasenshuriken",charge.snapshot);
                charge.caster.pather.StopDead();NinjutsuCastFeedback.UpdateCustom(charge.caster,1f-charge.ticks/(float)Mathf.Max(1,charge.totalTicks));charge.visual?.SetProgress(1f-charge.ticks/(float)Mathf.Max(1,charge.totalTicks));
                if(--charge.ticks>0)continue;
                if(charge.visual?.Destroyed==false)charge.visual.Destroy();NinjutsuCastFeedback.EndCustom(charge.caster,false);RasenshurikenSound.PlayLaunch(charge.caster);
                if(SageModeUtility.Active(charge.caster))
                {
                    AdvancedProjectileUtility.Launch(charge.caster,new LocalTargetInfo(charge.target),"NS_RasenshurikenProjectile");
                    Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_92A02784EA4F", charge.caster.LabelShort),charge.caster,MessageTypeDefOf.PositiveEvent,false);
                }
                else StartFastDash(charge.caster,charge.target,"rasenshuriken",null);
                rasenshurikenCharges.RemoveAt(i);
            }
            for(int i=fastDashes.Count-1;i>=0;i--)
            {
                FastDash dash=fastDashes[i];if(dash.caster?.Spawned!=true){fastDashes.RemoveAt(i);continue;}dash.caster.pather.StopDead();if(dash.targetThing?.Spawned==true&&dash.targetThing.Map==map)dash.target=dash.targetThing.Position;
                IntVec3 delta=dash.target-dash.caster.Position;if(Math.Max(Math.Abs(delta.x),Math.Abs(delta.z))<=1){FinishFastDash(dash);fastDashes.RemoveAt(i);continue;}
                IntVec3 next=dash.caster.Position+new IntVec3(Math.Sign(delta.x),0,Math.Sign(delta.z));
                if(!next.InBounds(map)||!next.Walkable(map)||next.GetFirstPawn(map)!=null)
                {
                    if(dash.kind=="chidori"){dash.target=next;dash.targetThing=next.InBounds(map)?next.GetFirstPawn(map) as Thing??next.GetEdifice(map):null;}
                    if(dash.target.InBounds(map))FinishFastDash(dash);
                    fastDashes.RemoveAt(i);continue;
                }
                if(dash.kind=="chidori")
                {
                    using var scope=BeastNinjutsuBoost.Enter(dash.caster,"NS_Chidori",dash.snapshot);
                    if(!dash.contactedWater)dash.contactedWater=LightningArts.TryWaterContact(dash.caster,
                        "NS_Chidori",next,new[]{dash.targetThing},18f,120,LightningBatteryCharging.Volley(dash.caster));
                    if(Visuals215.VfxMod.ActiveAtStartup)LightningArts.DrawArc(dash.caster.DrawPos,next.ToVector3Shifted(),map,1.05f);
                }
                FleckMaker.ThrowDustPuff(dash.caster.DrawPos,map,.65f);dash.caster.Position=next;dash.caster.Notify_Teleported(false,false);
            }
            TickElementalCharges();
        }
        private void FinishFastDash(FastDash dash)
        {
            using var boostScope=BeastNinjutsuBoost.Enter(dash.caster,dash.kind=="chidori"?"NS_Chidori":"NS_Rasenshuriken",dash.snapshot);
            if(dash.kind=="rasenshuriken"){ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail("NS_RasenshurikenField");if(def!=null){RasenshurikenField field=(RasenshurikenField)GenSpawn.Spawn(ThingMaker.MakeThing(def),dash.target,map);field.SetLauncher(dash.caster);RasenshurikenSound.PlayImpact(dash.target,map);}}
            else if(dash.kind=="chidori"){NinjutsuStageAudio.Impact(dash.caster,"NS_Chidori",dash.target,map);NinjutsuStageAudio.Finish(dash.caster,"NS_Chidori");ElementalEffects.Chidori(dash.caster,dash.targetThing!=null&&!dash.targetThing.Destroyed&&dash.targetThing.Spawned?new LocalTargetInfo(dash.targetThing):new LocalTargetInfo(dash.target),!dash.contactedWater);}
        }
        private class ScheduledShot{public Pawn caster;public IntVec3 target;public int ticks;public string defName;public NinjutsuCastSnapshot snapshot;}
        private class RasenshurikenCharge{public Pawn caster;public IntVec3 target;public int ticks;public int totalTicks;public RasenshurikenChargeVisual visual;public NinjutsuCastSnapshot snapshot;}
        private class FastDash{public Pawn caster;public IntVec3 target;public Thing targetThing;public string kind;public NinjutsuCastSnapshot snapshot;public bool contactedWater;}
    }
}
