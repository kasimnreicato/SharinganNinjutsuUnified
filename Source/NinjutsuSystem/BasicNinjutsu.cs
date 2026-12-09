using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public class CompProperties_Transformation:CompProperties_AbilityEffect
    {public HediffDef hediffDef;public float chakraCost=10f;public CompProperties_Transformation(){compClass=typeof(CompAbilityEffect_Transformation);}}
    public class CompAbilityEffect_Transformation:CompAbilityEffect
    {
        public new CompProperties_Transformation Props=>(CompProperties_Transformation)props;
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false){bool valid=target.Pawn!=null&&target.Pawn!=parent.pawn;if(!valid&&throwMessages)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_8289E0AE3FC8"),parent.pawn,MessageTypeDefOf.RejectInput,false);return valid;}
        public override bool GizmoDisabled(out string reason){if(!ChakraUtility.CanPay(parent.pawn,Props.chakraCost)){reason=NinjutsuSystem.NinjaLocalization.T("NAR_1F25C0C44665");return true;}reason=null;return false;}
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            Pawn caster=parent.pawn,disguise=target.Pawn;if(caster==null||disguise==null||!ChakraUtility.TrySpend(caster,Props.chakraCost))return;base.Apply(target,dest);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(caster.Map)).StartDelayedCast(caster,parent.def.defName,90,()=>
            {
                if(caster?.Spawned!=true)return;Hediff old=caster.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);if(old!=null)caster.health.RemoveHediff(old);Hediff added=caster.health.AddHediff(Props.hediffDef);added.TryGetComp<HediffComp_Transformation>()?.SetDisguise(disguise);ChakraUtility.Comp(caster)?.RecordUse(parent.def.defName);MoteMaker.ThrowText(caster.DrawPos,caster.Map,NinjutsuSystem.NinjaLocalization.T("NAR_C4E4324383E8", disguise.LabelShort),Color.white);
            });
        }
    }
    public class HediffCompProperties_Transformation:HediffCompProperties
    {public HediffCompProperties_Transformation(){compClass=typeof(HediffComp_Transformation);}}
    public class HediffComp_Transformation:HediffComp
    {
        private Pawn disguise;
        private Pawn visualPawn;
        private PawnRenderer visualRenderer;
        public Pawn Disguise=>disguise;
        // Keep race-specific appearance/components, but never borrow the real
        // target's render tree or its parallel preparation and movement caches.
        public PawnRenderer VisualRenderer => visualRenderer ?? (visualRenderer =
            disguise == null ? null : new PawnRenderer(disguise.RaceProps.Humanlike ? disguise : VisualPawn));
        public Pawn VisualPawn
        {
            get
            {
                if(disguise?.RaceProps?.Humanlike==true&&visualPawn==null)
                    visualPawn=TransformationVisual153.Create(disguise);
                if(TailedBeasts.IsUnique(disguise))return disguise;
                if(disguise?.RaceProps?.Humanlike==false&&visualPawn==null){visualPawn=PawnGenerator.GeneratePawn(disguise.kindDef,disguise.Faction,null);if(visualPawn!=null)visualPawn.gender=disguise.gender;}
                return visualPawn??disguise;
            }
        }
        public void SetDisguise(Pawn pawn){disguise=pawn;visualPawn=null;visualRenderer=null;EnemyInfiltration154.Refresh(parent?.pawn);TransformationRecognition155.Changed(parent?.pawn);}
        public override void CompPostPostRemoved(){base.CompPostPostRemoved();EnemyInfiltration154.Broken(parent?.pawn);}
        public override string CompLabelInBracketsExtra=>disguise?.LabelShort??NinjutsuSystem.NinjaLocalization.T("NAR_4A7D3D552701");
        public override void CompExposeData(){base.CompExposeData();Scribe_References.Look(ref disguise,"transformationDisguise");}
    }
    public static class TransformationUtility
    {
        public static HediffComp_Transformation Comp(Pawn pawn)=>pawn?.health?.hediffSet?.hediffs.Select(h=>h.TryGetComp<HediffComp_Transformation>()).FirstOrDefault(c=>c!=null);
        internal static bool HasAppearance(Pawn pawn)
        {var disguise=Comp(pawn)?.Disguise;return disguise!=null&&disguise!=pawn&&!disguise.Destroyed;}
        public static void Break(Pawn pawn,string reason=null){Hediff h=pawn?.health?.hediffSet?.hediffs.FirstOrDefault(x=>x.TryGetComp<HediffComp_Transformation>()!=null);if(h==null)return;pawn.health.RemoveHediff(h);EnemyInfiltration154.Broken(pawn);if(reason!=null&&pawn.Spawned)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_1189BF252DBF", pawn.LabelShort, reason),pawn,MessageTypeDefOf.NegativeEvent,false);}
    }

    [HarmonyPatch(typeof(Pawn),nameof(Pawn.DynamicDrawPhaseAt))]
    internal static class TransformationWorldDraw
    {
        // Intercept before ThingWithComps draws the caster's racial/body extras.
        // Renderer-only substitution leaves those originals visible while moving.
        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Pawn __instance,DrawPhase phase,Vector3 drawLoc,bool flip)
        {
            if(phase!=DrawPhase.Draw||!TransformationUtility.HasAppearance(__instance))return true;
            __instance.Drawer.renderer.RenderPawnAt(drawLoc);
            __instance.mechanitor?.DrawCommandRadius();
            return false;
        }
    }
    [HarmonyPatch(typeof(Pawn_PathFollower),"CostToMoveIntoCell",new[]{typeof(Pawn),typeof(IntVec3)})]
    public static class WaterWalkingPathPatch
    {
        public static void Postfix(Pawn pawn,IntVec3 c,ref float __result){AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail("NS_WaterWalking");if(def!=null&&pawn?.abilities?.GetAbility(def)!=null&&pawn.Map!=null&&c.InBounds(pawn.Map)&&pawn.Map.terrainGrid.TerrainAt(c).IsWater)__result=Mathf.Min(__result,13f);}
    }

    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.RenderPawnAt))]
    public static class TransformationRenderPatch
    {
        private static readonly FieldInfo PawnField=AccessTools.Field(typeof(PawnRenderer),"pawn");
        private static readonly MethodInfo GetDrawParms=AccessTools.Method(typeof(PawnRenderer),"GetDrawParms");
        private static readonly MethodInfo RenderPawnInternal=AccessTools.Method(typeof(PawnRenderer),"RenderPawnInternal");
        private static readonly MethodInfo PrepareRenderer=AccessTools.Method(typeof(PawnRenderer),"ParallelPreRenderPawnAt");
        private static readonly PropertyInfo DefaultFlags=AccessTools.Property(typeof(PawnRenderer),"DefaultRenderFlagsNow");
        [ThreadStatic] private static Pawn appearancePawn;

        internal static bool DrawingBorrowedAppearance(Pawn pawn) => pawn != null && pawn == appearancePawn;

        internal static bool DrawingBorrowedWeapon(Thing weapon) =>
            weapon is ThingWithComps held && appearancePawn?.equipment?.AllEquipmentListForReading.Contains(held) == true;

        [HarmonyPriority(Priority.First)]
        public static bool Prefix(PawnRenderer __instance, Vector3 drawLoc, Rot4? rotOverride, bool neverAimWeapon)
        {
            if (appearancePawn != null) return true;
            var caster = (Pawn)PawnField.GetValue(__instance);
            var comp = TransformationUtility.Comp(caster);
            var disguise = comp?.Disguise;
            if (!TransformationUtility.HasAppearance(caster)) return true;

            try
            {
                var rotation = rotOverride ?? caster.Rotation;
                var flags = (PawnRenderFlags)DefaultFlags.GetValue(__instance);
                if (neverAimWeapon) flags |= PawnRenderFlags.NeverAimWeapon;

                bool humanlike = disguise.RaceProps.Humanlike;
                appearancePawn = humanlike ? disguise : comp.VisualPawn;
                try
                {
                    var renderer = comp.VisualRenderer;
                    if (humanlike)
                        DrawHuman(renderer, drawLoc, rotation, neverAimWeapon, flags, InvisibilityUtility.GetAlpha(caster));
                    else
                    {
                        TransformationRenderTreeBindings.Initialize(renderer,appearancePawn);
                        PrepareRenderer.Invoke(renderer,new object[]{drawLoc,(Rot4?)rotation,neverAimWeapon});
                        renderer.RenderPawnAt(drawLoc, rotation, neverAimWeapon);
                    }
                }
                finally { appearancePawn = null; }

                DrawCasterEquipment(caster, drawLoc, rotation, flags);
                return false;
            }
            catch (Exception exception)
            {
                Log.ErrorOnce(NinjaLocalization.T("NAR_A85BEBFB880A", exception), caster.thingIDNumber ^ 0x5A17);
                return true;
            }
        }

        private static void DrawCasterEquipment(Pawn caster, Vector3 drawLoc, Rot4 rotation, PawnRenderFlags flags)
        {
            var position = drawLoc.WithYOffset(PawnRenderUtility.AltitudeForLayer(rotation == Rot4.North ? -10f : 90f));
            if (caster.carryTracker?.CarriedThing is Thing carried)
                PawnRenderUtility.DrawCarriedThing(caster, position, carried);
            else
                PawnRenderUtility.DrawEquipmentAndApparelExtras(caster, position, rotation, flags);
        }

        internal static void DrawHuman(PawnRenderer renderer,Vector3 drawLoc,Rot4 rotation,bool neverAimWeapon,PawnRenderFlags flags,float alpha)
        {
            TransformationRenderTreeBindings.Initialize(renderer,appearancePawn);
            PawnRenderTree tree=renderer.renderTree;
            if(tree==null||!tree.Resolved)throw new InvalidOperationException("Disguise render tree was not initialized.");
            AnimationDef sourceAnim = appearancePawn?.Drawer?.renderer?.CurAnimation;
            if (tree.currentAnimation != sourceAnim)
            {
                tree.currentAnimation = sourceAnim;
                tree.animationStartTick = appearancePawn?.Drawer?.renderer?.renderTree?.animationStartTick ?? -99999;
            }
            flags|=PawnRenderFlags.Clothes|PawnRenderFlags.Headgear;
            if(neverAimWeapon)flags|=PawnRenderFlags.NeverAimWeapon;
            PawnDrawParms parms=(PawnDrawParms)GetDrawParms.Invoke(renderer,new object[]{drawLoc,0f,rotation,renderer.CurRotDrawMode,flags});
            parms.tint.a=alpha;
            // This tree belongs exclusively to this transformation. Always prepare
            // current-frame matrices; never restore another pawn's old position.
            tree.ParallelPreDraw(parms);
            RenderPawnInternal.Invoke(renderer,new object[]{parms});
        }
    }
    [HarmonyPatch]
    internal static class TransformationBorrowedEquipmentPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras),
                new[] { typeof(Pawn), typeof(Vector3), typeof(Rot4), typeof(PawnRenderFlags) });
            yield return AccessTools.DeclaredMethod(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawCarriedThing),
                new[] { typeof(Pawn), typeof(Vector3), typeof(Thing) });
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn __0) => !TransformationRenderPatch.DrawingBorrowedAppearance(__0);
    }

    [HarmonyPatch]
    internal static class TransformationBorrowedWeaponPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming),
                new[] { typeof(Thing), typeof(Vector3), typeof(float) });
            yield return AccessTools.DeclaredMethod(typeof(PawnRenderUtility), "DrawCarriedWeapon",
                new[] { typeof(ThingWithComps), typeof(Vector3), typeof(Rot4), typeof(float) });
        }

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Thing __0) => !TransformationRenderPatch.DrawingBorrowedWeapon(__0);
    }

    [HarmonyPatch(typeof(GenHostility),nameof(GenHostility.HostileTo),new[]{typeof(Thing),typeof(Thing)})]
    public static class TransformationHostilityPatch
    {
        public static bool Prefix(Thing a,Thing b,ref bool __result){Pawn pa=a as Pawn,pb=b as Pawn;Pawn da=TransformationUtility.Comp(pa)?.Disguise,db=TransformationUtility.Comp(pb)?.Disguise;if(da?.Faction!=null&&da.Faction==b?.Faction){__result=false;return false;}if(db?.Faction!=null&&db.Faction==a?.Faction){__result=false;return false;}return true;}
    }
    [HarmonyPatch]
    public static class TransformationAttackBreakPatch
    {
        public static IEnumerable<MethodBase> TargetMethods()=>typeof(Verb).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Where(m=>m.Name==nameof(Verb.TryStartCastOn));
        public static void Prefix(Verb __instance){Pawn caster=__instance?.CasterPawn;if(caster==null||TransformationUtility.Comp(caster)==null)return;bool attack=__instance.verbProps?.IsMeleeAttack==true||__instance.verbProps?.defaultProjectile!=null;if(__instance is Verb_CastAbility abilityVerb&&abilityVerb.Ability?.def?.hostile==true)attack=true;if(attack)TransformationUtility.Break(caster,NinjutsuSystem.NinjaLocalization.T("NAR_42AC5A449050"));}
    }
}
