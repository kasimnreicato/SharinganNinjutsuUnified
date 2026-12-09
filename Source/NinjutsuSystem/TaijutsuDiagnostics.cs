using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Runs only on explicit opt-in in the disposable profile, never on a colony save.
    public class MapComponent_TaijutsuDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed;
        private readonly List<Thing> fixtures = new List<Thing>();
        public MapComponent_TaijutsuDiagnostics(Map map) : base(map) { }
        public override void MapComponentUpdate()
        {
            if (ran || Find.CurrentMap != map || !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("taijutsu-test") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            if (readyAt < 0) { readyAt = Time.realtimeSinceStartup + 10; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Run();
        }
        private Pawn PawnFixture(bool enemy = false)
        {
            var faction = enemy ? Find.FactionManager.AllFactions.First(f => f.HostileTo(Faction.OfPlayer) && !f.IsPlayer) : Faction.OfPlayer;
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, faction,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true, forceNoGear: true, allowAddictions: false, forbidAnyTitle: true));
            fixtures.Add(pawn);
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(h => h.def.isBad || h is Hediff_Injury || h is Hediff_MissingPart).ToList()) pawn.health.RemoveHediff(h);
            var affinity = ChakraAffinityUtility.Ensure(pawn); affinity.initialized = true; affinity.noChakra = true; affinity.innate.Clear(); affinity.acquired.Clear();
            ChakraUtility.Ensure(pawn); TaijutsuUtility.Ensure(pawn);
            return pawn;
        }
        private void Check(bool condition, string name)
        { if (condition) passed++; else failed++; Log.Message("[TaijutsuTest] " + (condition ? "PASS " : "FAIL ") + name); }
        private void Run()
        {
            int oldTick = Find.TickManager.TicksGame; Find.TickManager.Pause(); Rand.PushState(261006);
            Log.Message("[TaijutsuTest] BEGIN real pawns, native jobs, gates and Scribe; disposable profile.");
            try
            {
                Type ocularEntry = AccessTools.TypeByName("SharinganCybernetics.SharinganModEntry");
                object ocularSettings = AccessTools.Field(ocularEntry, "Settings").GetValue(null);
                bool eyeVisuals = (bool)AccessTools.Field(ocularSettings.GetType(), "drawHumanEyeOverlays").GetValue(ocularSettings);
                Check(!eyeVisuals, "legacy disabled eye visuals preference loads from isolated copied settings");
                var eyeWorker = (PawnRenderNodeWorker)Activator.CreateInstance(AccessTools.TypeByName("SharinganCybernetics.PawnRenderNodeWorker_SharinganEye"));
                Check(!eyeWorker.CanDrawNow(null, default(PawnDrawParms)), "disabled eye visuals prevent eye overlay rendering");
                Pawn pawn = PawnFixture(); var body = TaijutsuUtility.Ensure(pawn);
                Check(ChakraUtility.Comp(pawn) == null && body.Maximum == 100 && body.stamina == 100, "no-chakra pawn has independent stamina");
                body.PrepareTraining(); body.dailyAllocation = new List<int> {0,0,0,10};
                for (int i = 0; i < 12000; i++) body.TrainTick(2);
                Check(body.endurance == 10f && body.TodayTicks == 10000 && body.Maximum == 110f, "daily training caps at ten; endurance adds ten maximum");
                Find.TickManager.DebugSetTicksGame((oldTick / 60000 + 1) * 60000);
                body.dailyAllocation = new List<int> {0,10,0,0};
                for (int i = 0; i < 5000; i++) body.TrainTick(0);
                Check(body.strength == 5 && body.endurance == 10 && body.Today == 5 && body.Maximum == 115, "new day trains independent strength direction");
                string file = Path.Combine(GenFilePaths.SaveDataFolderPath, "taijutsu-fixture.xml");
                Scribe.saver.InitSaving(file, "taijutsuFixture"); body.CompExposeData(); Scribe.saver.FinalizeSaving();
                var copy = TaijutsuUtility.Ensure(PawnFixture());
                Scribe.loader.InitLoading(file); copy.CompExposeData(); Scribe.loader.FinalizeLoading();
                Check(copy.endurance == body.endurance && copy.strength == body.strength && copy.TodayTicks == body.TodayTicks && copy.stamina == body.stamina
                    && copy.dailyAllocation.SequenceEqual(body.dailyAllocation) && copy.dailySpent.Zip(body.dailySpent,(a,b)=>Math.Abs(a-b)<1e-9).All(x=>x),
                    "stamina, permanent growth and daily limit survive Scribe save/load");
                body.endurance = body.strength = body.agility = 8 * NinjaAttributes.PointsPerLevel;
                pawn.skills.GetSkill(SkillDefOf.Melee).Level = 0;
                TaijutsuUtility.Unlock(pawn);
                Check(TaijutsuUtility.Skills.All(id => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id)) != null), "four techniques unlock through body training with zero vanilla melee");
                Pawn untrained = PawnFixture(); untrained.skills.GetSkill(SkillDefOf.Melee).Level = 20; TaijutsuUtility.Unlock(untrained);
                Check(TaijutsuUtility.Skills.All(id => untrained.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id)) == null), "high melee alone does not bypass training");
                pawn.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed("NS_EightGates"));
                var training = EightGatesTrainingUtility.Ensure(pawn);
                pawn.skills.GetSkill(SkillDefOf.Melee).Level = 0;
                AccessTools.Field(training.GetType(), "restUntilTick").SetValue(training, TaijutsuUtility.Now + 120000);
                Check(training.RestTicksRemaining == 0, "old-save recovery data does not block gates");
                body.endurance = 1500;
                body.strength = body.agility = 12 * NinjaAttributes.PointsPerLevel;
                body.stamina = body.Maximum;
                for (int gate = 1; gate <= 8; gate++)
                {
                    body.stamina = TaijutsuUtility.GateRequirements[gate] - .01f;
                    bool reject = !EightGatesTrainingUtility.CanOpen(pawn, gate, out _);
                    body.stamina = TaijutsuUtility.GateRequirements[gate];
                    Check(reject && EightGatesTrainingUtility.CanOpen(pawn, gate, out _), "Gate " + gate + " exact current-stamina threshold");
                }
                Ability gates = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_EightGates"));
                var gateEffect = gates.comps.OfType<CompAbilityEffect_EightGates>().First();
                body.stamina = 40;
                AccessTools.Method(gateEffect.GetType(), "SetGate").Invoke(gateEffect, new object[] { pawn, 1 });
                Check(EightGatesTrainingUtility.CurrentGate(pawn) == 1 && body.stamina == 30, "opening pays 25 percent exactly");
                AccessTools.Method(gateEffect.GetType(), "SetGate").Invoke(gateEffect, new object[] { pawn, 1 });
                Check(body.stamina == 30, "selecting the already active gate does not charge again");
                float adjustment = 0;
                body.stamina = .001f;
                pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive")).TryGetComp<HediffComp_EightGates>().CompPostTick(ref adjustment);
                Check(EightGatesTrainingUtility.CurrentGate(pawn) == 0, "exhaustion closes a lower gate");
                body.stamina = 440;
                Check(EightGatesTrainingUtility.CanOpen(pawn, 6, out _), "Gate Six ignores melee and old rest data");
                AccessTools.Method(gateEffect.GetType(), "SetGate").Invoke(gateEffect, new object[] { pawn, 6 });
                var active = pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive"));
                for (int i = 0; i < 30; i++) EightGatesTrainingUtility.RecordTechniqueUse(pawn, "SC_Asakujaku");
                Check(EightGatesTrainingUtility.CanUseTechnique(pawn, "SC_Asakujaku", out _), "no per-session ultimate use limit");
                body.stamina = .001f; active.TryGetComp<HediffComp_EightGates>().CompPostTick(ref adjustment);
                Check(EightGatesTrainingUtility.CurrentGate(pawn) == 0 && training.RestTicksRemaining == 0,
                    "high-gate exhaustion has no recovery lock");
                AccessTools.Field(training.GetType(), "restUntilTick").SetValue(training, 0); body.stamina = 1300;
                AccessTools.Method(gateEffect.GetType(), "SetGate").Invoke(gateEffect, new object[] { pawn, 8 });
                active = pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive"));
                var death = active.TryGetComp<HediffComp_EightGates>(); body.stamina = 0; death.CompPostTick(ref adjustment);
                Check(EightGatesTrainingUtility.CurrentGate(pawn) == 8 && !EightGatesTrainingUtility.CanOpen(pawn, 0, out _), "empty stamina cannot escape the death gate");
                AccessTools.Field(death.GetType(), "deathGateTicks").SetValue(death, 3599); death.CompPostTick(ref adjustment);
                Check(pawn.Dead, "death gate retains its fatal deadline");
                Pawn low = PawnFixture(), high = PawnFixture();
                var highBody = TaijutsuUtility.Get(high);
                float oldDamage=high.GetStatValue(StatDefOf.MeleeDamageFactor),oldCooldown=high.GetStatValue(StatDefOf.MeleeCooldownFactor),oldMovement=high.GetStatValue(StatDefOf.MoveSpeed);
                highBody.strength = 180; highBody.agility = 180; highBody.endurance = 180;
                Check(high.GetStatValue(StatDefOf.MeleeDamageFactor) > oldDamage
                    && high.GetStatValue(StatDefOf.MeleeCooldownFactor) < oldCooldown
                    && highBody.CostFactor < TaijutsuUtility.Get(low).CostFactor
                    && high.GetStatValue(StatDefOf.MoveSpeed) > oldMovement, "physical attributes separately improve damage, speeds and stamina economy");
                float walking = high.GetStatValue(StatDefOf.MoveSpeed); highBody.stamina = 0;
                Check(Math.Abs(high.GetStatValue(StatDefOf.MoveSpeed) - walking) < .001f, "spending stamina does not oscillate base walking speed");
                TestSharedTraining(); TestChakraBranches(); TestLightningBatteryCharging();
                TestCombat();
            }
            catch (Exception error) { Check(false, "unexpected exception: " + error); }
            finally
            {
                if (Scribe.mode == LoadSaveMode.Saving) Scribe.saver.ForceStop();
                else if (Scribe.mode != LoadSaveMode.Inactive) Scribe.loader.ForceStop();
                foreach (Thing fixture in fixtures) if (!fixture.Destroyed) fixture.Destroy(DestroyMode.Vanish);
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause(); Rand.PopState();
                Log.Message($"[TaijutsuTest] SUMMARY pass={passed} fail={failed}; fixtures removed; no colony save writes.");
            }
            if (NinjutsuSystem.NinjaLaunchArguments216.Passed("taijutsu-preview"))
            {
                Pawn preview = PawnFixture();
                var body = TaijutsuUtility.Ensure(preview); body.endurance = 1500; body.stamina = body.Maximum;
                body.strength = body.agility = 8 * NinjaAttributes.PointsPerLevel;
                TaijutsuUtility.Unlock(preview);
                IntVec3 cell = GenRadial.RadialCellsAround(map.Center, 50f, true).First(c => c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map) == null);
                GenSpawn.Spawn(preview, cell, map);
                IntVec3 spot = GenRadial.RadialCellsAround(cell, 5f, false).First(c => c.InBounds(map) && c.Standable(map) && c.GetEdifice(map) == null && c.GetFirstPawn(map) == null);
                GenSpawn.Spawn(ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_TaijutsuTrainingSpot")), spot, map);
                Find.Selector.ClearSelection(); Find.Selector.Select(preview); CameraJumper.TryJumpAndSelect(preview);
                Log.Message("[TaijutsuTest] preview pawn and training spot retained only in disposable map; no save.");
            }
        }
        private void TestLightningBatteryCharging()
        {
            Pawn p=PawnFixture();var a=ChakraAffinityUtility.Get(p);a.noChakra=false;a.primary=4;a.innate.Add(4);ChakraUtility.Ensure(p);
            IntVec3 origin=GenRadial.RadialCellsAround(map.Center,30f,false).First(c=>c.InBounds(map)&&c.Standable(map)&&c.GetEdifice(map)==null&&c.GetFirstPawn(map)==null);
            GenSpawn.Spawn(p,origin,map);
            var battery=(Building)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Battery"));fixtures.Add(battery);
            IntVec3 cell=GenRadial.RadialCellsAround(origin,5f,false).First(c=>c.InBounds(map)&&GenAdj.OccupiedRect(c,Rot4.North,battery.def.size).Cells.All(x=>x.InBounds(map)&&x.Standable(map)&&x.GetEdifice(map)==null&&x.GetFirstPawn(map)==null));
            GenSpawn.Spawn(battery,cell,map);battery.SetFaction(Faction.OfPlayer);
            var energy=battery.TryGetComp<CompPowerBattery>();energy.SetStoredEnergyPct(0f);int hp=battery.HitPoints;
            bool charged=LightningBatteryCharging.TryCharge(p,"NS_LightningPulse",battery,918273);
            Check(charged&&Math.Abs(energy.StoredEnergy-600f)<.01f&&battery.HitPoints==hp,"small lightning charges a friendly native battery to 600 Wd without damage");
            energy.DrawPower(100f);LightningBatteryCharging.TryCharge(p,"NS_LightningPulse",battery,918273);
            Check(Math.Abs(energy.StoredEnergy-500f)<.01f,"same cast cannot recharge the battery twice");
            Check(!LightningBatteryCharging.TryCharge(p,"NS_Kirin",battery,918274),"thunderfall is excluded from charging");
            LightningBatteryCharging.TryCharge(p,"NS_LightningPulse",battery,918275);
            Check(Math.Abs(energy.StoredEnergy-600f)<.01f,"a new cast can refill a partially charged battery without overfilling");
        }
        private void TestChakraBranches()
        {
            Pawn p=PawnFixture();var a=ChakraAffinityUtility.Get(p);a.noChakra=false;a.innate.Add(0);a.primary=0;
            ChakraUtility.Ensure(p);var c=ChakraUtility.Comp(p);var b=TaijutsuUtility.Get(p);b.PrepareTraining();
            b.dailyAllocation=new List<int>{2,1,1,0,3,3};b.dailySpent=new List<double>{0,0,0,0,0,0};
            float start=c.TrainedCapacity;
            foreach(int branch in new[]{4,0,5})for(int i=0;i<5000;i++)c.TrainBranchTick(branch);
            for(int i=0;i<2000;i++){b.TrainTick(0);b.TrainTick(1);}
            Check(c.TrainedCapacity==start+2f&&c.sealControl==3f&&c.natureMastery==3f&&b.strength==1f&&b.agility==1f&&Math.Abs(b.dailySpent.Sum()-10d)<.000001,"six branches share exactly ten points and capacity grows only in its branch");
            b.dailyAllocation=new List<int>{0,0,0,0,10,0};c.TrainBranchTick(4);
            Check(c.sealControl==3f,"redistributing six-branch plan does not refund points");
            c.sealControl=1000;c.natureMastery=1000;
            Check(Math.Abs(ChakraTrainingRules.ChargeFactor(p,"NS_Rasengan")-.7f)<.0001f&&Math.Abs(ChakraTrainingRules.PowerFactor(p,ChakraNature.Fire)-1.5f)<.0001f,"thousand-point seal and nature bonuses match configured balance");
            Check(ChakraTrainingRules.ChargeFactor(p,"NS_EightGates")==1f,"chakra training does not alter taijutsu hand seals");
            c.sealControl=2000;
            for(int i=0;i<60;i++)c.RecordUse("NS_WindHandBlade");
            Check(ChakraTrainingRules.Instant(p,"NS_WindHandBlade",.75f)&&!ChakraTrainingRules.Instant(p,"NS_Rasengan",1.6f),"instant seal casting requires a mastered small technique");
            Pawn clone=PawnFixture();ChakraAffinityUtility.Get(clone).noChakra=false;ChakraUtility.Ensure(clone);
            var copy=ChakraUtility.Comp(clone);copy.CopyForWoodClone(c);
            Check(copy.sealControl==c.sealControl&&copy.natureMastery==c.natureMastery,"clone inheritance copies all chakra branch attributes");
        }
        private void TestSharedTraining()
        {
            Pawn p = PawnFixture(); var a = ChakraAffinityUtility.Get(p); a.noChakra = false; a.innate.Add(0); a.primary = 0;
            ChakraUtility.Ensure(p); var c = ChakraUtility.Comp(p); var b = TaijutsuUtility.Get(p);
            b.PrepareTraining(); b.dailyAllocation = new List<int> { 6, 2, 1, 1 };
            float capacity = c.TrainedCapacity;
            for (int i=0;i<8000;i++) c.TrainCapacityTick();
            for (int kind=0;kind<3;kind++) for(int i=0;i<4000;i++) b.TrainTick(kind);
            Check(c.TrainedCapacity == capacity+6 && b.strength==2 && b.agility==1 && b.endurance==1 && Math.Abs(b.dailySpent.Sum()-10)<.000001,
                "shared quota allocates 6 chakra and 2/1/1 body points exactly");
            b.dailyAllocation = new List<int> {10,0,0,0}; c.TrainCapacityTick();
            Check(c.TrainedCapacity == capacity+6, "editing allocation cannot refund a spent daily budget");
            Find.TickManager.DebugSetTicksGame((TaijutsuUtility.Now/60000+1)*60000);
            for(int i=0;i<11000;i++) c.TrainCapacityTick();
            Check(c.TrainedCapacity == capacity+16 && b.Today==0, "new day permits ten chakra points while keeping the saved plan");
            var copy=TaijutsuUtility.Get(PawnFixture()); copy.CopyFrom(b); copy.dailyAllocation[1]=1;
            Check(b.dailyAllocation[1]==0, "clone training plans have independent collections");
            Check(b.DamageFactor < 1.01f && b.AttackSpeedFactor < 1.01f && b.DodgeBonus==0,
                "small attributes do not multiply combat through maximum stamina");
            Thing shot=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_RasenshurikenProjectile"));
            AccessTools.Field(shot.GetType(),"spinTicks").SetValue(shot,3);
            Check((float)AccessTools.Property(shot.GetType(),"SpinAngle").GetValue(shot)==72f,"flying Rasenshuriken rotates 24 degrees per tick");
            Type eyeType=AccessTools.TypeByName("SharinganCybernetics.HediffComp_Rinnegan");
            var eyePart=p.RaceProps.body.AllParts.First(x=>x.def.defName=="Eye");
            var eye=p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_RinneganHediff"),eyePart);
            object eyeComp=eye.TryGetComp<HediffComp>();
            eyeComp=((HediffWithComps)eye).comps.First(x=>x.GetType()==eyeType);
            int windows=Find.WindowStack.Windows.Count;
            AccessTools.Method(eyeType,"EnsureProvenance").Invoke(eyeComp,null);
            var arts=(System.Collections.IEnumerable)AccessTools.Property(eyeType,"InheritedTechniques").GetValue(eyeComp);
            string chosen=string.Join(",",arts.Cast<object>());
            AccessTools.Method(eyeType,"EnsureProvenance").Invoke(eyeComp,null);
            Check(arts.Cast<object>().Count()==1 && chosen==string.Join(",",((System.Collections.IEnumerable)AccessTools.Property(eyeType,"InheritedTechniques").GetValue(eyeComp)).Cast<object>())
                && Find.WindowStack.Windows.Count==windows,"editor Rinnegan rolls one stable technique without a choice menu");
            var mangekyoPart=p.RaceProps.body.AllParts.First(x=>x.def.defName=="Eye" && x!=eyePart);
            var mangekyo=(HediffWithComps)p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_MangekyoHediff"),mangekyoPart);
            var mangekyoComp=mangekyo.comps.First(x=>x.GetType().Name=="HediffComp_MangekyoTechnique");
            Check(AccessTools.Property(mangekyoComp.GetType(),"Technique").GetValue(mangekyoComp).ToString()!="Izanagi"
                && Find.WindowStack.Windows.Count==windows,"editor Mangekyo grants a usable random technique without a menu");
        }
        private void TestCombat()
        {
            IntVec3 origin = map.Center;
            bool found = false;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 50, true))
                if (Enumerable.Range(0, 7).SelectMany(x => Enumerable.Range(0, 3).Select(z => cell + new IntVec3(x, 0, z)))
                    .All(c => c.InBounds(map) && c.Standable(map) && c.GetEdifice(map) == null && c.GetFirstPawn(map) == null))
                { origin = cell; found = true; break; }
            if (!found) { Check(false, "clear combat fixture arena"); return; }
            Pawn caster = PawnFixture(), victim = PawnFixture(true), friend = PawnFixture();
            GenSpawn.Spawn(caster, origin, map); GenSpawn.Spawn(victim, origin + new IntVec3(5, 0, 0), map); GenSpawn.Spawn(friend, origin + new IntVec3(0, 0, 2), map);
            caster.skills.GetSkill(SkillDefOf.Melee).Level = 12;
            var body = TaijutsuUtility.Ensure(caster); body.strength = 1; body.stamina = 100; TaijutsuUtility.Unlock(caster);
            foreach (string id in TaijutsuUtility.Skills) caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));
            var ability = caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_DynamicEntry"));
            var effect = ability.comps.OfType<CompAbilityEffect_Taijutsu>().First();
            Check(ability.verb.WarmupTime == 0, "physical techniques execute without hand-seal warmup");
            Check(effect.Valid(new LocalTargetInfo(victim)) && !effect.Valid(new LocalTargetInfo(friend)), "dash accepts hostile pawn and rejects allies");
            victim.Position = origin + new IntVec3(20, 0, 0); victim.Notify_Teleported(false, true);
            Check(!effect.Valid(new LocalTargetInfo(victim)), "dash cannot select beyond its actual range");
            victim.Position = origin + new IntVec3(5, 0, 0); victim.Notify_Teleported(false, true);
            float before = body.stamina;
            effect.Apply(victim, victim);
            Check(caster.Position == origin && caster.CurJob?.def.defName == "NS_TaijutsuStrike" && body.stamina < before,
                "dash starts native movement job and pays stamina without teleporting");
            for (int i = 0; i < 1200 && caster.CurJob?.def.defName == "NS_TaijutsuStrike"; i++)
            { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1); map.pathFinder.PathFinderTick(); caster.pather.PatherTick(); caster.jobs.JobTrackerTick(); System.Threading.Thread.Sleep(1); }
            Log.Message("[TaijutsuTest] dash final cell=" + caster.Position + " target=" + victim.Position + " job=" + caster.CurJob?.def.defName);
            Check(caster.Position != origin && victim.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(), "native dash reaches enemy and inflicts damage");
            Check(NinjutsuPractice.Value(caster, "NS_DynamicEntry") > 0, "successful physical technique raises mastery without chakra");
            Check(body.meleeAttacksRemaining == 2, "successful technique schedules two ordinary melee followups");
            Check(effect.Props.damage == 21f && caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_LionsBarrage"))
                .comps.OfType<CompAbilityEffect_Taijutsu>().First().Props.damage == 26.25f, "basic technique damage reduced by 25 percent");
            body.stamina = 0;
            Check(effect.GizmoDisabled(out _) && !effect.Valid(new LocalTargetInfo(victim)), "exhausted stamina blocks active techniques");
            Check(caster.TryGetAttackVerb(victim, false, false) != null, "normal melee remains available at zero stamina");
            var spot = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_TaijutsuTrainingSpot"));
            fixtures.Add(spot); GenSpawn.Spawn(spot, origin + new IntVec3(0, 0, 1), map);
            body.stamina = 100;
            Check(Enumerable.Range(1,3).All(i=>DailyTraining.Can(caster,i)),"training plan permits all three body directions");
            ((Building_TaijutsuTrainingSpot)spot).TryStartTraining(caster,2);
            Check(caster.CurJob?.def.defName == "NS_TaijutsuTraining" && body.trainingDirection == 2, "training menu action starts native job and saves endurance focus");
            for(int i=0;i<1000 && !caster.Position.AdjacentTo8WayOrInside(spot.Position);i++)
            { Find.TickManager.DebugSetTicksGame(TaijutsuUtility.Now+1); map.pathFinder.PathFinderTick(); caster.pather.PatherTick(); caster.jobs.JobTrackerTick(); }
            float endurance=body.endurance, adjustment=0;
            for(int i=0;i<120;i++)
            { Find.TickManager.DebugSetTicksGame(TaijutsuUtility.Now+1); caster.jobs.JobTrackerTick(); body.CompPostTick(ref adjustment); }
            Check(caster.Position!=spot.Position && caster.Position.AdjacentTo8WayOrInside(spot.Position) && body.endurance>endurance,
                "dummy training gains endurance from an adjacent cell rather than standing inside it");
            Check(!spot.Destroyed && spot.def.drawerType==DrawerType.RealtimeOnly,"dummy remains intact and uses its realtime wooden model");
            Pawn fighter = PawnFixture(), opponent = PawnFixture(true);
            GenSpawn.Spawn(fighter, origin + new IntVec3(2, 0, 2), map);
            GenSpawn.Spawn(opponent, origin + new IntVec3(3, 0, 2), map);
            fighter.skills.GetSkill(SkillDefOf.Melee).Level = 12;
            var fighterBody = TaijutsuUtility.Ensure(fighter); fighterBody.strength = 1;
            TaijutsuUtility.Unlock(fighter);
            foreach (string id in TaijutsuUtility.Skills) fighter.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));
            fighter.drafter.Drafted = true;
            fighter.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait), JobCondition.InterruptForced);
            fighter.stances.SetStance(new Stance_Mobile());
            fighterBody.meleeAttacksRemaining = 2;
            Log.Message("[TaijutsuTest] followup readiness draft=" + fighter.Drafted + " down=" + fighter.Downed
                + " forced=" + fighter.CurJob?.playerForced + " job=" + fighter.CurJob?.def.defName
                + " queue=" + fighter.jobs.jobQueue.Count + " restrained=" + FiveElementUtility.Restrained(fighter)
                + " busy=" + fighter.stances.FullBodyBusy + " stunned=" + fighter.stances.stunner.Stunned);
            TaijutsuUtility.TryCombat(fighter);
            Check(fighter.CurJob?.def == JobDefOf.AttackMelee && fighter.CurJob.maxNumMeleeAttacks == 2,
                "automatic combat follows skills with native melee rather than another skill");
            Job meleeJob = fighter.CurJob; TaijutsuUtility.TryCombat(fighter);
            Check(fighter.CurJob == meleeJob, "automatic decisions do not restart an ongoing melee combo");
            bool resumedTechnique = false;
            var nativeTick = AccessTools.Method(typeof(Pawn), "Tick");
            var nativeInterval = AccessTools.Method(typeof(Pawn), "TickInterval");
            for (int i = 0; i < 1800 && !resumedTechnique && !opponent.Downed && !opponent.Dead; i++)
            {
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1);
                map.pathFinder.PathFinderTick(); nativeTick.Invoke(fighter, null);
                nativeInterval.Invoke(fighter, new object[] { 1 });
                resumedTechnique = fighter.CurJob?.ability != null || fighter.CurJob?.def.defName == "NS_TaijutsuStrike";
            }
            Check(resumedTechnique, "native pawn ticks complete the melee phase before resuming a technique");
            Log.Message("[TaijutsuTest] next decision job=" + fighter.CurJob?.def.defName + " ability=" + fighter.CurJob?.ability?.def.defName
                + " phase=" + fighterBody.meleeAttacksRemaining + " enemy down=" + opponent.Downed);
            Check(fighter.CurJob?.ability != null || fighter.CurJob?.def.defName == "NS_TaijutsuStrike",
                "automatic combat can select a technique again after normal melee");
        }
    }
}
