using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    public sealed class Hediff_NinjaClanTraining : HediffWithComps { public override bool Visible => false; }

    public sealed class HediffCompProperties_NinjaClanTraining : HediffCompProperties
    {
        public HediffCompProperties_NinjaClanTraining() { compClass = typeof(HediffComp_NinjaClanTraining); }
    }

    // The first preparation is permanent. Spawn/load hooks never restore removed
    // eyes, spent reserves, consumed techniques or the pawn's original faction.
    public sealed class HediffComp_NinjaClanTraining : HediffComp
    {
        public string clan, factionDef;
        public int rank, eyeStage;
        public bool initialized;
        public int nextCastTick;
        public string lastAbility;
        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref clan, "ninjaClan");
            Scribe_Values.Look(ref factionDef, "ninjaClanFactionDef");
            Scribe_Values.Look(ref rank, "ninjaClanRank");
            Scribe_Values.Look(ref eyeStage, "ninjaClanEyeStage");
            Scribe_Values.Look(ref initialized, "ninjaClanInitialized");
            Scribe_Values.Look(ref nextCastTick, "ninjaClanNextCastTick");
            Scribe_Values.Look(ref lastAbility, "ninjaClanLastAbility");
        }
    }

    public static class NinjaClanPawns
    {
        public const string TrainingDef = "SC_NinjaClanTraining";
        public static HediffComp_NinjaClanTraining Training(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .Select(h => h.TryGetComp<HediffComp_NinjaClanTraining>()).FirstOrDefault(c => c != null);

        public static void Prepare(Pawn pawn, string factionDefName = null, int rank = -1)
        {
            if (pawn?.RaceProps?.Humanlike != true || pawn.Dead || pawn.health?.hediffSet == null ||
                pawn.skills == null || pawn.abilities == null || CloneTacticsPolicy.IsClone(pawn)) return;
            HediffComp_NinjaClanTraining marker = Training(pawn);
            NinjaClanProfile profile = factionDefName == null ? NinjaClanRules.ForPawn(pawn) : NinjaClanRules.ForDef(factionDefName);
            ClanBloodlines228.Ensure(pawn,profile);
            if (marker?.initialized == true) return;
            if (profile == null) return;
            HediffDef training = DefDatabase<HediffDef>.GetNamedSilentFail(TrainingDef);
            if (training == null) return;
            if (marker == null) marker = pawn.health.AddHediff(training).TryGetComp<HediffComp_NinjaClanTraining>();
            if (marker == null) return;
            int role = Mathf.Clamp(rank < 0 ? pawn.kindDef?.GetModExtension<NinjaClanPawnExtension>()?.rank ?? 0 : rank, 0, 2);
            float raidStrength = NinjaClanRaids.Strength(pawn);
            if (role == 0 && raidStrength > 0f && StableRoll(pawn.thingIDNumber, 0x52331E19u) < raidStrength * 3500f)
                role = 1;
            NinjaOriginUtility.Prepare(pawn, role == 1 ? 160f : 80f, role == 1 ? 9 : role == 2 ? 7 : 6,
                role == 1 ? 8 : role == 2 ? 6 : 5, false);
            HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Ensure(pawn);
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (affinity == null || chakra == null) return;
            affinity.noChakra = false;
            affinity.primary = Mathf.Clamp(profile.Nature, 0, 4);
            if (!affinity.innate.Contains(affinity.primary)) affinity.innate.Add(affinity.primary);
            IEnumerable<string> arts = (profile.NinjaArts ?? Array.Empty<string>())
                .Concat(role == 1 ? profile.EliteArts ?? Array.Empty<string>() : role == 2 ? profile.TraderArts ?? Array.Empty<string>() : Array.Empty<string>())
                .Distinct();
            foreach (string id in arts)
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(id);
                if (def == null) continue;
                if (NatureUtility.TryNatureOf(id, out ChakraNature nature) && !affinity.Knows(nature)) affinity.Unlock(nature, false);
                if (pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
            }
            marker.clan = profile.Id; marker.factionDef = profile.FactionDef; marker.rank = role;
            marker.eyeStage = EyeStage(pawn.thingIDNumber, profile.FactionDef, role, raidStrength);
            if (marker.eyeStage > 0) GiveEyes(pawn, marker.eyeStage);
            if (profile.Id == "Hyuga") Byakugan.InitializeClanPawn(pawn, role);
            chakra.chakra = chakra.Maximum;
            marker.initialized = true;
        }

        // Stable per identity and independent of the global generation random stream.
        internal static int EyeStage(int identity, string factionDef, int rank) => EyeStage(identity, factionDef, rank, 0f);

        internal static int EyeStage(int identity, string factionDef, int rank, float raidStrength)
        {
            if (factionDef != "SC_UchihaFaction") return 0;
            int roll = StableRoll(identity, 0xA73C598Du);
            if (rank == 1 && roll < Mathf.Lerp(10f, 500f, raidStrength)) return 3;
            if (rank == 1 && roll < Mathf.Lerp(510f, 3500f, raidStrength)) return 2;
            return roll < (rank == 1 ? 6000 : rank == 2 ? 1500 : 2500) ? 1 : 0;
        }

        private static int StableRoll(int identity, uint seed)
        {
            unchecked
            {
                uint x = (uint)identity ^ seed;
                x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16;
                return (int)(x % 10000);
            }
        }

        private static void GiveEyes(Pawn pawn, int stage)
        {
            HediffDef eyeDef = DefDatabase<HediffDef>.GetNamedSilentFail(stage == 3 ? "SC_EternalMangekyoHediff" : stage == 2 ? "SC_MangekyoHediff" : "SC_TripleTomoeHediff");
            if (eyeDef == null || pawn.RaceProps.body == null) return;
            bool previous = HediffComp_MangekyoTechnique.SuppressAutomaticAwakening;
            try
            {
                HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = stage >= 2;
                foreach (BodyPartRecord eye in pawn.RaceProps.body.AllParts.Where(p => NinjaBloodlines.CanAwakenEye(pawn, p)).Take(2).ToList())
                {
                    Hediff hediff = pawn.health.AddHediff(eyeDef, eye);
                    if (stage >= 2)
                    {
                        var technique = hediff.TryGetComp<HediffComp_MangekyoTechnique>();
                        var primary = NinjaEnemyOcular147.Technique(pawn.thingIDNumber);
                        technique?.SetInstalledOrigin(pawn, eye.Label, primary);
                        if (stage == 3) technique?.SetInheritedTechniques(primary,
                            primary == MangekyoTechnique.Amaterasu ? MangekyoTechnique.Tsukuyomi : MangekyoTechnique.Amaterasu);
                    }
                }
            }
            finally { HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = previous; }
            SharinganAbilityUtility.Sync(pawn);
        }

        public static void SetBountyEyes156(Pawn pawn,int stage)
        {
            if(pawn==null||pawn.Spawned)return;
            var marker=Training(pawn);if(marker==null||marker.eyeStage==stage)return;
            foreach(var eye in pawn.health.hediffSet.hediffs.Where(h=>h.def.defName!=Byakugan.Eye&&NinjaResearch156.EyeResearch(h.def.defName)!=null).ToList())
            {
                var part=eye.Part;var spawn=eye.def.spawnThingOnRemoved;
                try{eye.def.spawnThingOnRemoved=null;pawn.health.RemoveHediff(eye);if(part!=null)pawn.health.RestorePart(part);}
                finally{eye.def.spawnThingOnRemoved=spawn;}
            }
            marker.eyeStage=Mathf.Clamp(stage,0,3);
            if(stage>0)GiveEyes(pawn,stage);SharinganAbilityUtility.Sync(pawn);
        }

        public static bool AutomaticAttack(string id) => !string.IsNullOrEmpty(id) && id != "NS_SlashingDance" &&
            !DraftedAutoCasting.ManualOnly(id) && !SealingRules.IsSeal(id) &&
            (ShadowCloneCombatUtility.IsAttackAbility(id) || id == HyugaTaijutsu.Palm || id == HyugaTaijutsu.AirPalm ||
             id == HyugaTaijutsu.OneHundredTwentyEight || id == "SC_SharinganGenjutsu" ||
             id == "SC_SharinganGenjutsuDual" || id == "SC_Amaterasu" || id == "SC_Tsukuyomi");

        internal static bool Ready(Pawn pawn, bool requireTraining = true)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || pawn.Faction == null || pawn.Faction == Faction.OfPlayer ||
                pawn.IsPrisoner || pawn.InMentalState || pawn.jobs == null || (requireTraining && Training(pawn)?.initialized != true) ||
                pawn.stances?.FullBodyBusy == true || pawn.stances?.stunner?.Stunned == true ||
                pawn.CurJob?.ability != null || pawn.CurJob?.playerForced == true ||
                HyugaTaijutsu.Status(pawn, HyugaTaijutsu.ChainDef) != null || HyugaRotation.Active(pawn) || FiveElementUtility.Restrained(pawn) ||
                NinjutsuCastFeedback.TryGet(pawn, out _, out _)) return false;
            string job = pawn.CurJob?.def?.defName;
            if (job != null && (job.StartsWith("Flee", StringComparison.Ordinal) || job.StartsWith("ExitMap", StringComparison.Ordinal) || job == "Kidnap")) return false;
            return (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(pawn.Map)).Busy(pawn) != true &&
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Busy(pawn) != true &&
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map)).Busy(pawn) != true &&
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Busy(pawn) != true;
        }

        internal static bool Enemy(Pawn actor, Pawn enemy) => enemy != null && enemy != actor && enemy.Spawned &&
            enemy.Map == actor.Map && !enemy.Dead && !enemy.Downed && enemy.HostileTo(actor) &&
            !enemy.ThreatDisabled(actor) && !InvisibilityUtility.IsPsychologicallyInvisible(enemy);

        public static bool TryAutomaticCast(Pawn pawn)
        {
            if (Ready(pawn) && Training(pawn)?.initialized==true)
            {
                var disguise=DefDatabase<AbilityDef>.GetNamedSilentFail("NS_Transformation");
                if(disguise!=null && pawn.abilities.GetAbility(disguise)==null)pawn.abilities.GainAbility(disguise);
            }
            if (EnemyInfiltration154.Handle(pawn)) return true;
            if(WoodTactics.TryNPC(pawn))return true;
            if (NinjaEnemyOcular147.TryOpen(pawn)) return true;
            if (!Ready(pawn)) return false;
            HediffComp_NinjaClanTraining marker = Training(pawn);
            int now = Find.TickManager.TicksGame;
            if (now < marker.nextCastTick) return false;
            List<Pawn> enemies = EnemyBattleAI161.Targets(pawn,pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>
                pawn.Position.DistanceToSquared(p.Position)<=1600f));
            if (enemies.Count == 0) return false;
            if(EnemyBattleAI161.Support(pawn))return true;
            Pawn nearest=enemies.OrderBy(e=>pawn.Position.DistanceToSquared(e.Position)).First();
            if (marker.clan == "Hyuga" && pawn.Position.InHorDistOf(nearest.Position, 14f) &&
                !HyugaTaijutsu.HasMode(pawn))
            {
                var mode = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(Byakugan.Mode));
                LocalTargetInfo self = pawn;
                if (mode != null && EnemyBattleAI161.Usable(mode) && mode.CanApplyOn(self) &&
                    mode.EffectComps?.Any(c => !c.Valid(self, false)) != true)
                {
                    Job open = mode.GetJob(self, LocalTargetInfo.Invalid);
                    if (open != null)
                    {
                        pawn.jobs.StartJob(open, JobCondition.InterruptForced);
                        marker.nextCastTick = now + 90;
                        marker.lastAbility = Byakugan.Mode;
                        return true;
                    }
                }
            }
            if (marker.clan == "Hyuga" && TryHyugaSupport(pawn, nearest, enemies, marker, now)) return true;
            if (EnemyBattleAI161.TryConceal(pawn, nearest))
            {
                marker.nextCastTick = now + 120;
                marker.lastAbility = HiddenMist.Ability;
                return true;
            }
            bool ranged=pawn.equipment.Primary?.def.IsRangedWeapon==true||pawn.abilities.AllAbilitiesForReading.Any(a=>AutomaticAttack(a.def.defName)&&a.verb.EffectiveRange>=8);
            if(ranged&&!(marker.clan=="Hyuga"&&HyugaTaijutsu.HasMode(pawn))&&
                pawn.Position.InHorDistOf(nearest.Position,4)&&EnemyBattleAI161.Reposition(pawn,nearest))return true;
            var choices=(from enemy in enemies
                from ability in pawn.abilities.AllAbilitiesForReading.Where(a=>Mokuton.Art(a.def.defName)==null&&AutomaticAttack(a.def.defName))
                let score=EnemyBattleAI161.Score(pawn,ability,enemy)+
                    (marker.clan=="Hyuga"&&pawn.Position.InHorDistOf(enemy.Position,1.9f)?
                    ability.def.defName==HyugaTaijutsu.OneHundredTwentyEight?40:
                    ability.def.defName==HyugaTaijutsu.Palm?24:0:0)
                where score> -1000
                orderby score descending,enemy.thingIDNumber,ability.def.defName
                select new {ability,enemy}).ToList();
            foreach(var choice in choices)
            {
                Ability ability=choice.ability;Pawn enemy=choice.enemy;
                if(!EnemyBattleAI161.Usable(ability)||!EnemyCastPacing155.CanUse(pawn,ability.def))continue;
                LocalTargetInfo aim=enemy;
                if(!ability.verb.ValidateTarget(aim,false)){
                    if(!ability.verb.targetParams.canTargetLocations)continue;aim=enemy.Position;
                }
                if(!ability.verb.ValidateTarget(aim,false)||!ability.verb.CanHitTarget(aim)||!ability.CanApplyOn(aim)||
                    ability.EffectComps?.Any(c=>!c.Valid(aim,false)||!c.AICanTargetNow(aim))==true||
                    ability.ConfirmationDialog(aim,()=>{})!=null||!FriendlySafe(pawn,enemy,ability))continue;
                Job cast=ability.GetJob(aim,LocalTargetInfo.Invalid);if(cast==null)continue;
                cast.expiryInterval=900;cast.checkOverrideOnExpire=true;cast.playerForced=false;
                pawn.jobs.StartJob(cast,JobCondition.InterruptForced);EnemyCastPacing155.Queued(pawn,ability.def);
                EnemyBattleAI161.Queued(pawn,ability,enemy);marker.nextCastTick=now+120;marker.lastAbility=ability.def.defName;return true;
            }
            return false;
        }

        private static bool TryHyugaSupport(Pawn pawn, Pawn nearest, List<Pawn> enemies,
            HediffComp_NinjaClanTraining marker, int now)
        {
            if (!HyugaTaijutsu.HasMode(pawn) || !EnemyBattleAI161.AttackAllowed(HyugaTaijutsu.Palm)) return false;
            int nearby = enemies.Count(e => pawn.Position.InHorDistOf(e.Position, 4.5f));
            var choices = new List<string>();
            if ((nearby >= 2 || nearby > 0 && pawn.health.summaryHealth.SummaryHealthPercent < .65f) &&
                (NinjutsuMod.Settings?.enemyAreaJutsu ?? true)) choices.Add(HyugaTaijutsu.Rotation);
            if (pawn.Position.InHorDistOf(nearest.Position, 6f) &&
                HyugaTaijutsu.Status(pawn, HyugaTaijutsu.LionsDef) == null) choices.Add(HyugaTaijutsu.TwinLions);
            foreach (string id in choices)
            {
                var ability = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id));
                LocalTargetInfo self = pawn;
                if (!EnemyBattleAI161.AttackAllowed(id) || !EnemyBattleAI161.Usable(ability) || !ability.CanApplyOn(self) ||
                    ability.EffectComps?.Any(c => !c.Valid(self, false)) == true) continue;
                Job job = ability.GetJob(self, LocalTargetInfo.Invalid);
                if (job == null) continue;
                job.playerForced = false;
                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
                marker.nextCastTick = now + 90;
                marker.lastAbility = id;
                return true;
            }
            return false;
        }

        private static bool FriendlySafe(Pawn pawn, Pawn enemy, Ability ability)
        {
            string id = ability.def.defName;
            if (id == "SC_SharinganGenjutsu" || id == "SC_SharinganGenjutsuDual" || id == "SC_Tsukuyomi") return true;
            float factor = MasteryUtility.RangeFactor(pawn, id);
            float radius = id == "NS_GreatFireball" ? NinjutsuGrowth.FireballRadius(pawn) :
                id == "NS_PhoenixFire" ? 3f * factor : id == "NS_FlameBullet" ? 4f * factor :
                id == "NS_EarthBullet" ? 1.45f * factor : id == "NS_WaterBullet" ? 1.35f * factor :
                id == "NS_GroundLightning" ? 7.5f * factor : id == "NS_GreatFireDestruction" ? 12f * factor :
                id == "NS_GreatVacuumBullet" ? 6f * factor : id == "NS_EarthBoulder" ? 4.5f * factor :
                id == "NS_FourPillarBind" ? 3.1f * factor : id == "NS_Kirin" ? 9f * factor :
                id == "NS_GreatWaterfall" ? 12f * factor : id == "SC_Amaterasu" ? 3.5f : 0;
            bool directional = id == "NS_WindBreakthrough" || id == "NS_VacuumBullets" || id == "NS_GreatVacuumBullet" ||
                id == "NS_FireDragonFlame" || id == "NS_GreatFireAnnihilation" || id == "NS_FalseDarkness" ||
                id == "NS_WaterWildWave" || id == "NS_GreatWaterfall" || id == "NS_EarthFlowSurge" ||
                id == "NS_WaterCuttingWave" || id == "NS_WindBlades" || id == "NS_LightningPulse";
            Vector3 direction = (enemy.Position - pawn.Position).ToVector3().normalized;
            float length = Mathf.Max(pawn.Position.DistanceTo(enemy.Position), ability.verb.EffectiveRange);
            foreach (Pawn other in pawn.Map.mapPawns.AllPawnsSpawned)
            {
                if (other == pawn || other == enemy || other.Dead || other.HostileTo(pawn)) continue;
                if (radius > 0 && other.Position.DistanceTo(enemy.Position) <= radius + .75f) return false;
                if (!directional) continue;
                Vector3 offset = (other.Position - pawn.Position).ToVector3();
                float forward = Vector3.Dot(offset, direction);
                if (forward < 0 || forward > length + 2f) continue;
                float width = id == "NS_VacuumBullets" || id == "NS_FireDragonFlame" || id == "NS_WaterCuttingWave" ||
                    id == "NS_WindBlades" || id == "NS_LightningPulse" ? 1.5f * factor :
                    id == "NS_GreatVacuumBullet" ? 4.5f * factor : Mathf.Min(14f * factor, 1.5f + forward * .65f);
                if ((offset - direction * forward).magnitude <= width + .75f) return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    internal static class NinjaClanGenerationPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn __result) => NinjaClanPawns.Prepare(__result);
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup), new[] { typeof(Map), typeof(bool) })]
    internal static class NinjaClanSpawnPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn __instance) => NinjaClanPawns.Prepare(__instance);
    }

    public sealed class MapComponent_NinjaClanCombat : MapComponent
    {
        readonly List<Pawn> tickPawns=new List<Pawn>();
        MapComponent_NinjaPawnTickSchedule tickSchedule;
        public MapComponent_NinjaClanCombat(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            tickPawns.Clear();
            var spawned=(tickSchedule??(tickSchedule=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaPawnTickSchedule>(map)))).DueNow();
            var player=Faction.OfPlayer;
            for(int i=0;i<spawned.Count;i++)
            {
                Pawn pawn=spawned[i];
                if(pawn.Faction!=null&&pawn.Faction!=player&&pawn.IsHashIntervalTick(60))tickPawns.Add(pawn);
            }
            foreach (Pawn pawn in tickPawns)
                NinjaClanPawns.TryAutomaticCast(pawn);
        }
    }

    // Older saves keep HediffWithComps in their serialized Class attribute.
    // Hide that existing object too, preserving every saved training/AI field.
    [HarmonyPatch(typeof(Hediff),"get_Visible")]
    public static class NinjaClanTrainingVisibilityPatch
    {
        public static void Postfix(Hediff __instance,ref bool __result)
        { if(__instance?.def?.defName==NinjaClanPawns.TrainingDef)__result=false; }
    }
}
