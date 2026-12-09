using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Explicit isolated test profile only. Never activates in a colony.
    public sealed class MapComponent_FullAbility17Diagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1;
        private int pass, fail;
        private IntVec3 origin;
        private Pawn caster, victim;
        private HashSet<Thing> originals;
        private List<MapComponent> effects;
        private List<GameComponent> gameEffects;
        private readonly HashSet<string> seen = new HashSet<string>();
        private float peakDamage;
        public MapComponent_FullAbility17Diagnostics(Map map) : base(map) { }
        public override void MapComponentUpdate()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("all-ability-test") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/five-elements-qa",StringComparison.OrdinalIgnoreCase)) return;
            if (readyAt < 0) { readyAt = Time.realtimeSinceStartup + 10; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true;
            Find.TickManager.Pause();
            effects = map.components.Where(c => (c.GetType().Namespace == "NinjutsuSystem" || c.GetType().Namespace == "SharinganCybernetics") &&
                !c.GetType().Name.Contains("Diagnostics") && !c.GetType().Name.Contains("Test") && !c.GetType().Name.Contains("Preview")).ToList();
            gameEffects = Current.Game.components.Where(c => (c.GetType().Namespace == "NinjutsuSystem" || c.GetType().Namespace == "SharinganCybernetics") && !c.GetType().Name.Contains("Diagnostics")).ToList();
            origin = new IntVec3(map.Size.x/2,0,map.Size.z/2);
            foreach (IntVec3 cell in new CellRect(origin.x-35,origin.z-35,70,70))
            {
                foreach (Thing t in cell.GetThingList(map).ToList()) if (!(t is Pawn)) t.Destroy(DestroyMode.Vanish);
                map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);
            }
            originals = new HashSet<Thing>(map.listerThings.AllThings);
            var defs = DefDatabase<AbilityDef>.AllDefsListForReading.Where(d => (d.defName.StartsWith("NS_") || d.defName.StartsWith("SC_")) && !new[]{"NS_SlashingDance","SC_DustReleaseGenkai","SC_DustReleaseKengai"}.Contains(d.defName)).OrderBy(d=>d.defName).ToList();
            if(NinjutsuSystem.NinjaLaunchArguments216.Passed("all-extra-only"))defs.Clear();
            Log.Message("[AllAbility17] BEGIN actual native Activate, delayed effects, native projectiles, melee, menu callbacks; definitions="+defs.Count);
            foreach (AbilityDef def in defs)
            {
                try { Run(def); }
                catch (Exception e) { Check(false,def.defName,e.ToString()); }
                finally { Clean(); }
            }
            try { Evolution(); } catch(Exception e) { Check(false,"evolution",e.ToString()); } finally { Clean(); }
            try { Extras(); } catch(Exception e) { Check(false,"extra features",e.ToString()); } finally { Clean(); }
            Log.Message($"[AllAbility17] SUMMARY pass={pass} fail={fail}; isolated quicktest only; no save written.");
            Find.TickManager.Pause();
        }
        private Pawn Make(bool player, bool human = true)
        {
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(human ? PawnKindDefOf.Colonist : PawnKindDefOf.Thrumbo,
                player ? Faction.OfPlayer : Faction.OfAncientsHostile,forceGenerateNewPawn:true,canGeneratePawnRelations:false,
                mustBeCapableOfViolence:true,forceNoGear:true,forceNoIdeo:true,forbidAnyTitle:true));
            // Random generated age injuries or missing eyes are unrelated to
            // ability correctness. Use intact, healthy damage fixtures.
            foreach(var h in p.health.hediffSet.hediffs.ToList())p.health.RemoveHediff(h);
            GenSpawn.Spawn(p,origin + new IntVec3(player?0:5,0,0),map);
            if(player)
            {
                var a=ChakraAffinityUtility.Ensure(p);a.noChakra=false;a.initialized=true;a.primary=0;a.innate=new List<int>{0,1,2,3,4};
                ChakraUtility.Ensure(p);
                var chakra=ChakraUtility.Comp(p);
                foreach(var skill in p.skills.skills)skill.Level=20;
                foreach(string id in NinjutsuLearning.All) chakra.Learn(id,100000);
                chakra.Learn(FlyingRaijinLearning.Record,100000);
                FlyingRaijinLearning.Sync(p);
                foreach(string id in NinjutsuLearning.All)p.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));
                AccessTools.Field(typeof(HediffComp_Chakra),"trainedCapacity").SetValue(chakra,10000f);
                AccessTools.Field(typeof(HediffComp_Chakra),"masteryUses").SetValue(chakra,NinjutsuLearning.All.ToDictionary(s=>s,s=>50));
                chakra.chakra=chakra.Maximum;chakra.naturalEnergy=chakra.NaturalEnergyMaximum;
                var body=TaijutsuUtility.Ensure(p);body.endurance=10000;body.stamina=body.Maximum;
                p.drafter.Drafted=true;
                foreach(var part in p.RaceProps.body.AllParts.Where(b=>b.def.defName=="Eye").Take(2))
                {
                    var eye=p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_RinneganHediff"),part).TryGetComp<HediffComp_Rinnegan>();
                    AccessTools.Field(typeof(HediffComp_Rinnegan),"inheritedTechniques").SetValue(eye,new List<int>{0,1,2,3,4});
                    AccessTools.Field(typeof(HediffComp_Rinnegan),"amenotejikara").SetValue(eye,true);
                }
                SharinganAbilityUtility.Sync(p);
            }
            p.jobs.StopAll();p.pather.StopDead();return p;
        }
        private void Run(AbilityDef def)
        {
            caster=Make(true);
            bool human=def.defName.Contains("Genjutsu")||def.defName.Contains("Hypnosis")||def.defName.Contains("Tsukuyomi")||def.defName.Contains("Koto")||def.defName.Contains("Soul")||def.defName.Contains("RinneTensei");
            victim=Make(false,human);
            seen.Clear();peakDamage=0;
            bool sawStun=false;
            string id=def.defName;
            if(id.StartsWith("NS_Leaf")||id=="NS_DancingLeaf"||id=="NS_LionsBarrage"||id=="NS_DynamicEntry")victim.Position=origin+new IntVec3(1,0,0);
            if(id=="SC_Izanagi")
            {
                var old=caster.health.hediffSet.hediffs.First(h=>h.def.defName=="SC_RinneganHediff");var part=old.Part;caster.health.RemoveHediff(old);
                var eye=caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_EternalMangekyoHediff"),part).TryGetComp<HediffComp_MangekyoTechnique>();
                AccessTools.Field(typeof(HediffComp_MangekyoTechnique),"technique").SetValue(eye,4);
            }
            if(id=="NS_WaterClone")
                foreach(IntVec3 c in new CellRect(origin.x-5,origin.z-5,16,11))map.terrainGrid.SetTerrain(c,DefDatabase<TerrainDef>.GetNamed("WaterShallow"));
            if(id=="NS_MysticalPalm") caster.TakeDamage(new DamageInfo(DamageDefOf.Blunt,8,0,-1,victim));
            if(id=="SC_RinneTensei") victim.Kill(null);
            if(id=="SC_Asakujaku"||id=="SC_Hirudora"||id=="SC_Sekizo"||id=="SC_NightGuy")
            {
                Hediff gate=caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive"));gate.Severity=id=="SC_Asakujaku"?6:id=="SC_Hirudora"?7:8;
            }
            if(id=="SC_KamuiRelease")
            {
                var kamuiEye=caster.health.hediffSet.hediffs.Select(h=>h.TryGetComp<HediffComp_Rinnegan>()).First(e=>e!=null);
                AccessTools.Field(typeof(HediffComp_Rinnegan),"inheritedTechniques").SetValue(kamuiEye,new List<int>{(int)MangekyoTechnique.Kamui});
                kamuiEye.TryStoreInKamui(victim);
            }
            if(id=="SC_NingendoSoulExtract")victim.Position=origin+new IntVec3(2,0,0);
            if(id=="SC_FlyingRaijinBlink")
            {
                caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed("SC_FlyingRaijinMark"));
                caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("SC_FlyingRaijinMark")).Activate(victim,victim);
            }
            caster.abilities.GainAbility(def);
            Ability ability=caster.abilities.GetAbility(def);
            var self=new HashSet<string>{"NS_EightGates","NS_ShadowClone","NS_MultiShadowClone","NS_WaterClone","SC_WoodClone","NS_Rasengan","NS_OdamaRasengan","NS_SageMode","NS_LightningChakraMode","NS_WaterWalking","SC_Susanoo","SC_Izanagi","SC_KamuiIntangibility","SC_KamuiTravel","SC_KamuiRelease","SC_InsightMode","SC_InsightModeDual","SC_ShriRaGuard","NS_MysticalPalm","SC_SuperShinraTensei"};
            if(FiveElementCatalog.Get(id)?.Target=="self")self.Add(id);
            LocalTargetInfo target=id=="NS_BodyFlicker"?new LocalTargetInfo(origin+new IntVec3(5,0,4)):self.Contains(id)?new LocalTargetInfo(caster):id=="SC_RinneTensei"?new LocalTargetInfo(victim.Corpse):new LocalTargetInfo(victim);
            IntVec3 oldCaster=caster.Position,oldVictim=victim.Position;
            int things=map.listerThings.AllThings.Count;
            float oldEnergy=ChakraUtility.Comp(caster).chakra;
            var oldSelf=new HashSet<string>(caster.health.hediffSet.hediffs.Select(h=>h.def.defName));
            var oldTarget=new HashSet<string>(victim.health.hediffSet.hediffs.Select(h=>h.def.defName));
            bool valid=(ability.comps??new List<AbilityComp>()).OfType<CompAbilityEffect>().All(c=>c.Valid(target,false));
            bool disabled=ability.GizmoDisabled(out string disabledReason);
            bool activated=ability.Activate(target,target);
            ResolveMenus(id=="SC_NingendoSoulExtract"||id=="NS_EightGates"?1:0);
            if(Find.Targeter.IsTargeting && AccessTools.Field(typeof(Targeter),"action").GetValue(Find.Targeter) is Action<LocalTargetInfo> action)
            { action(id=="SC_Amenotejikara"?new LocalTargetInfo(caster):new LocalTargetInfo(origin+new IntVec3(2,0,4)));Find.Targeter.StopTargeting(); }
            bool melee=id=="NS_Rasengan"||id=="NS_OdamaRasengan"||id=="NS_Chidori"||id=="NS_EarthFist"||id=="NS_WindHandBlade"||id=="NS_FireDragonClaw"||id=="NS_FireAnnihilationStrike"||id=="NS_LightningFangs";
            for(int tick=0;tick<(id=="SC_SuperShinraTensei"?900:600);tick++)
            {
                Step();
                sawStun|=victim.stances?.stunner?.Stunned==true;
                if(melee&&tick>=180&&tick%15==0&&victim.Spawned&&!victim.Dead&&peakDamage<=0)
                {
                    caster.Position=CellFinder.RandomClosewalkCellNear(victim.Position,map,1);
                    caster.stances.SetStance(new Stance_Mobile());caster.meleeVerbs.TryMeleeAttack(victim,null,true);
                }
                foreach(var h in caster.health.hediffSet.hediffs)if(!oldSelf.Contains(h.def.defName)&&(h.def.defName.StartsWith("NS_")||h.def.defName.StartsWith("SC_")))seen.Add("self:"+h.def.defName);
                foreach(var h in victim.health.hediffSet.hediffs)if(!oldTarget.Contains(h.def.defName)&&(h.def.defName.StartsWith("NS_")||h.def.defName.StartsWith("SC_")))seen.Add("target:"+h.def.defName);
                peakDamage=Mathf.Max(peakDamage,victim.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity));
            }
            bool damaged=peakDamage>0||victim.Dead||victim.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().Any();
            bool effect=seen.Count>0||damaged||victim.InMentalState||victim.Faction==Faction.OfPlayer||caster.Position!=oldCaster||victim.Position!=oldVictim||!victim.Spawned||map.listerThings.AllThings.Count!=things;
            bool offensive=FiveElementCatalog.Get(id)!=null&&!self.Contains(id)&&id!="NS_WaterVortex"||new[]{"NS_GreatFireball","NS_PhoenixFire","NS_GreatFireAnnihilation","NS_Rasenshuriken","NS_EarthBullet","NS_WindBreakthrough","NS_GroundLightning","NS_WaterShockwave","SC_KamuiWarp","SC_Amaterasu","SC_NingendoSoulExtract","SC_Asakujaku","SC_Hirudora","SC_Sekizo","SC_NightGuy","NS_LeafWhirlwind","NS_DynamicEntry","NS_DancingLeaf","NS_LionsBarrage"}.Contains(id)||melee;
            bool success=activated&&valid&&!disabled&&effect&&(!offensive||damaged);
            if(id.Contains("Genjutsu"))success=activated&&sawStun;
            if(id=="SC_SuperShinraTensei")success=activated&&damaged;
            if(id=="NS_MysticalPalm")success=activated&&caster.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity)<8;
            if(id=="NS_WaterWalking")
            { map.terrainGrid.SetTerrain(origin,DefDatabase<TerrainDef>.GetNamed("WaterShallow"));float cost=10000;WaterWalkingPathPatch.Postfix(caster,origin,ref cost);success=ability!=null&&cost==13; }
            if(id=="SC_RinneTensei")success=activated&&!victim.Dead&&victim.Spawned;
            Check(success,id,$"valid={valid} disabled={disabled}:{disabledReason} activate={activated} damage={peakDamage:0.##} dead={victim.Dead} moved={caster.Position!=oldCaster}/{victim.Position!=oldVictim} spawned={victim.Spawned} effects={string.Join(",",seen)} energySpent={oldEnergy-ChakraUtility.Comp(caster).chakra:0.##}");
        }
        private void ResolveMenus(int selection=0)
        {
            for(int i=0;i<3;i++)
            {
                FloatMenu menu=Find.WindowStack.Windows.OfType<FloatMenu>().LastOrDefault();if(menu==null)return;
                var options=AccessTools.Field(typeof(FloatMenu),"options").GetValue(menu) as List<FloatMenuOption>;
                var option=options?.Where(o=>o.action!=null).Skip(selection).FirstOrDefault();menu.Close(false);option?.action();selection=0;
            }
        }
        private void Step()
        {
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+1);
            foreach(var c in effects)c.MapComponentTick();
            foreach(var c in gameEffects)c.GameComponentTick();
            foreach(var t in map.listerThings.AllThings.Where(t=>!originals.Contains(t)).ToList())if(t.Spawned&&!t.Destroyed)t.DoTick();
        }
        private void Evolution()
        {
            caster=Make(true);
            foreach(var h in caster.health.hediffSet.hediffs.Where(h=>h.def.defName.Contains("Rinnegan")).ToList())caster.health.RemoveHediff(h);
            BodyPartRecord part=caster.RaceProps.body.AllParts.First(p=>p.def.defName=="Eye");
            var hEye=caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_SingleTomoeHediff"),part);
            foreach(string next in new[]{"SC_DoubleTomoeHediff","SC_TripleTomoeHediff","SC_MangekyoHediff","SC_EternalMangekyoHediff"})
            {
                var comp=hEye.TryGetComp<HediffComp_SharinganEvolution>();comp.AddProgress(comp.Props.threshold,"QA17");
                hEye=caster.health.hediffSet.hediffs.FirstOrDefault(h=>h.Part==part&&h.def.defName==next);
                Check(hEye!=null,"evolution:"+next,"actual threshold reached and same eye replaced");if(hEye==null)return;
                if(next=="SC_MangekyoHediff")ResolveMenus();
            }
            bool old=SharinganModEntry.Settings.enableAutomaticRinnegan;
            try{SharinganModEntry.Settings.enableAutomaticRinnegan=true;caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_HashiramaCellsHediff"));RinneganAwakening.TryAwakenAll(caster);Check(RinneganUtility.HasRinnegan(caster),"evolution:Rinnegan","eternal eye plus Hashirama cells awakens Rinnegan");}finally{SharinganModEntry.Settings.enableAutomaticRinnegan=old;}
        }
        private void Clean()
        {
            Find.Targeter.StopTargeting();
            foreach(var w in Find.WindowStack.Windows.OfType<FloatMenu>().ToList())w.Close(false);
            foreach(var t in map.listerThings.AllThings.Where(t=>!originals.Contains(t)).ToList())if(!t.Destroyed)t.Destroy(DestroyMode.Vanish);
            if(victim!=null&&!victim.Destroyed)victim.Destroy(DestroyMode.Vanish);
            foreach(IntVec3 c in new CellRect(origin.x-10,origin.z-10,24,21))map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);
            for(int i=0;i<5;i++)Step();
        }
        private void Extras()
        {
            caster=Make(true);victim=Make(false);
            // Verify actual player-facing readiness, then the ordinary cooldown gate.
            var def=DefDatabase<AbilityDef>.GetNamed("SC_SuperShinraTensei");caster.abilities.GainAbility(def);var art=caster.abilities.GetAbility(def);
            float rawFocus=caster.psychicEntropy.CurrentPsyfocus;
            Check(!art.GizmoDisabled(out _)&&art.CanCast&&caster.psychicEntropy.CurrentPsyfocus==rawFocus,"Rinnegan UI without psylink","native eligibility accepts zero-cost ocular art; tracker value unchanged="+rawFocus);
            art.StartCooldown(300);Check(art.GizmoDisabled(out _)&&!art.CanCast,"Rinnegan cooldown retained","cooldown still blocks the same native ability");
            var vanilla=DefDatabase<AbilityDef>.GetNamed("Stun");caster.abilities.GainAbility(vanilla);
            Check(caster.abilities.GetAbility(vanilla).GizmoDisabled(out _),"vanilla psycast prerequisites retained","unlinked caster cannot use the vanilla Stun psycast");
            // Six native Susanoo melee stat stages, including legacy DefNames.
            float baseline=caster.GetStatValue(StatDefOf.MeleeDamageFactor);
            string[] forms=SusanooForms.Defs;float[] expected=SusanooForms.Attacks;
            for(int i=0;i<forms.Length;i++){var h=caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed(forms[i]));float factor=caster.GetStatValue(StatDefOf.MeleeDamageFactor,applyPostProcess:true,cacheStaleAfterTicks:0)/baseline;Check(Math.Abs(factor-expected[i])<.01f,"Susanoo stage "+(i+1),"actual melee stat multiplier="+factor);caster.health.RemoveHediff(h);}
            // Memory branch is separate from the lethal soul branch in the main suite.
            var record=victim.skills.GetSkill(SkillDefOf.Shooting);record.Level=15;record.xpSinceLastLevel=500;
            var receiver=caster.skills.GetSkill(SkillDefOf.Shooting);receiver.Level=5;receiver.xpSinceLastLevel=0;
            AccessTools.Method(typeof(CompAbilityEffect_NingendoSoulExtract),"ExtractMemory").Invoke(null,new object[]{caster,victim});
            Check(!victim.Dead&&(receiver.Level>5||receiver.xpSinceLastLevel>0),"Ningendo memory branch","living victim's skill experience transferred to caster");
            // Native projectile impact interception exercises the registered overload patch.
            caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_ShriRaGuardActive"));
            Projectile shot=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Bullet_AssaultRifle"));GenSpawn.Spawn(shot,caster.Position,map);
            shot.Launch(victim,shot.DrawPos,new LocalTargetInfo(caster),new LocalTargetInfo(caster),ProjectileHitFlags.IntendedTarget,false);
            float before=caster.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity);
            AccessTools.Method(shot.GetType(),"Impact",new[]{typeof(Thing),typeof(bool)}).Invoke(shot,new object[]{caster,false});
            Check(caster.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity)==before,"Rinnegan projectile guard","actual native bullet impact intercepted without injury");
            // Small lightning can store power; falling lightning remains damaging.
            var battery=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Battery"));GenSpawn.Spawn(battery,origin+new IntVec3(2,0,3),map);
            var power=battery.TryGetComp<CompPowerBattery>();float initial=power.StoredEnergy;
            LightningBatteryCharging.TryCharge(caster,"NS_LightningPulse",battery,7319);
            Check(Math.Abs(power.StoredEnergy-initial-600)<.1f,"lightning battery 600 Wd","actual CompPowerBattery energy="+power.StoredEnergy);
            LightningBatteryCharging.TryCharge(caster,"NS_LightningPulse",battery,7319);Check(power.StoredEnergy<=600.1f,"battery no duplicate volley energy","same cast did not charge twice");
            Check(!LightningBatteryCharging.Eligible("NS_Kirin"),"Kirin battery exclusion","falling lightning does not recharge a battery");
            // Native kill hooks must credit the owner's eye rather than just direct AddProgress.
            Clean();caster=Make(true);victim=Make(false);
            foreach(var h in caster.health.hediffSet.hediffs.Where(h=>h.def.defName.Contains("Rinnegan")).ToList())caster.health.RemoveHediff(h);
            var eye=caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_DoubleTomoeHediff"),caster.RaceProps.body.AllParts.First(p=>p.def.defName=="Eye"));
            int oldProgress=eye.TryGetComp<HediffComp_SharinganEvolution>().Progress;
            victim.Kill(new DamageInfo(DamageDefOf.ExecutionCut,99999,999,-1,caster));
            Check(eye.TryGetComp<HediffComp_SharinganEvolution>().Progress>oldProgress,"Sharingan native kill credit","native Pawn.Kill increased original eye evolution progress");
            // Compare each actual color's particle kind distribution at birth.
            var particles=map.GetComponent<MapComponent_GreenGatesParticles>();
            for(int color=0;color<3;color++)
            {
                particles.MapRemoved();Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+1);particles.Emit(caster,6,color);
                var list=(IList)AccessTools.Field(typeof(MapComponent_GreenGatesParticles),"particles").GetValue(particles);
                Check(list.Count==192&&list.Cast<object>().All(p=>{int kind=(int)p.GetType().GetField("kind").GetValue(p);return kind/2==color;}),"Gate aura birth color "+color,"192 dense birth particles routed to correct native color pair");
            }
            Clean();caster=Make(true);victim=Make(false);
            caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed("NS_SageMode"));var sage=caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_SageMode"));
            sage.Activate(caster,caster);for(int i=0;i<180;i++)Step();sage.ResetCooldown();sage.Activate(caster,caster);
            Check(caster.health.hediffSet.hediffs.Any(h=>h.def.defName=="NS_SageModeActive"),"Sage charge completion","second native activation completes accumulated charge into Sage Mode");
            sage.ResetCooldown();sage.Activate(caster,caster);Check(!caster.health.hediffSet.hediffs.Any(h=>h.def.defName=="NS_SageModeActive"),"Sage manual close","third native activation closes Sage Mode");
            // Cast Tsukuyomi onto three controlled sensitivities through its actual effect.
            foreach(float sensitivity in new[]{.2f,.7f,1.8f})
            {
                Clean();caster=Make(true);victim=Make(false);
                var fix=new HediffDef{defName="QA17_Sensitivity",hediffClass=typeof(Hediff),stages=new List<HediffStage>{new HediffStage{statOffsets=new List<StatModifier>{new StatModifier{stat=StatDefOf.PsychicSensitivity,value=sensitivity-victim.GetStatValue(StatDefOf.PsychicSensitivity)}}}}};
                victim.health.AddHediff(fix);caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed("SC_Tsukuyomi"));
                bool activated=caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("SC_Tsukuyomi")).Activate(victim,victim);
                Check(activated&&(victim.InMentalState||victim.Downed||victim.health.hediffSet.hediffs.Any(h=>h.def.defName.StartsWith("SC_Tsukuyomi"))),"Tsukuyomi sensitivity "+sensitivity,"actual cast produced mental state, downing or slow fallback");
            }
            Clean();caster=Make(true);
            map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            float dry=RainLightning.Power(map);
            var rain=map.GetComponent<MapComponent_SteamRainfall>();
            AccessTools.Field(typeof(MapComponent_SteamRainfall),"rainUntil").SetValue(rain,0);
            AccessTools.Field(typeof(MapComponent_SteamRainfall),"nextRain").SetValue(rain,0);
            bool rained=false;
            for(int attempt=0;attempt<20&&!rained;attempt++)
            {
                foreach(var cell in new CellRect(origin.x-15,origin.z-15,30,30))rain.Contact(cell);
                Find.TickManager.DebugSetTicksGame((Find.TickManager.TicksGame/600+1)*600);rain.MapComponentTick();rained=map.weatherManager.curWeather.defName=="Rain";
            }
            int until=(int)AccessTools.Field(typeof(MapComponent_SteamRainfall),"rainUntil").GetValue(rain);
            Check(rained&&until-Find.TickManager.TicksGame==7500,"steam rainfall duration","repeated outdoor contacts caused native Rain for exactly 7500 ticks (3 game hours)");
            Check(rained&&Math.Abs(RainLightning.Power(map)-dry*1.5f)<.01f,"rain strengthens falling lightning","native rain weather raises the Kirin power factor by 50 percent");
            if(rained){Find.TickManager.DebugSetTicksGame((until/60+1)*60);rain.MapComponentTick();Check(map.weatherManager.curWeather.defName!="Rain","steam rain expires","native weather returns to prior dry weather after the short rain interval");}
        }
        private void Check(bool success,string name,string detail){if(success)pass++;else fail++;string line=$"[AllAbility17] {(success?"PASS":"FAIL")} {name}: {detail}";Log.Message(line);File.AppendAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"all-ability-progress.txt"),line+"\n");}
    }
}
