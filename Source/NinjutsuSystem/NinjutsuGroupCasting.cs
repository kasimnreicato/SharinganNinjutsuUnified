using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjutsuGroupCastUtility
    {
        public static bool IsNinjutsu(Ability ability) => ability?.def?.defName != null &&
            (ability.def.defName.StartsWith("NS_", StringComparison.Ordinal) ||
             (ability.def.defName.StartsWith("SC_", StringComparison.Ordinal) &&
              ability.def.defName != "SC_BanshoTenin" && ability.def.defName != "SC_Amenotejikara" &&
              ability.def.defName != "SC_ChibakuTensei"));

        public static List<Ability> SelectedAbilities(Ability origin)
        {
            if (origin?.pawn == null || Find.Selector == null) return new List<Ability>();
            if (CommonCloneSelection.AppliesTo(origin.pawn) && !CommonCloneSelection.Includes(origin.def))
                return new List<Ability>();
            List<Pawn> pawns = Find.Selector.SelectedObjects.OfType<Pawn>().Distinct().ToList();
            if (pawns.Count == 0) pawns.Add(origin.pawn);
            return pawns.Where(p => p.Faction == Faction.OfPlayer && p.Map == origin.pawn.Map)
                .Select(p => p.abilities?.GetAbility(origin.def)).Where(a => a != null).ToList();
        }

        public static bool Ready(Ability ability, out string reason)
        {
            Pawn pawn = ability?.pawn;
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || pawn.InMentalState)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_B8E93AAF900D"); return false; }
            if (ability.OnCooldown)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_E08C4EAFC1B2", Mathf.CeilToInt(ability.CooldownTicksRemaining / 60f)); return false; }
            if (ability.GizmoDisabled(out reason)) return false;
            if (!ability.CanCast || !ability.CanQueueCast)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_9614E44A9A97"); return false; }
            reason = null; return true;
        }

        public static bool Valid(Ability ability, LocalTargetInfo target)
        {
            if (!Ready(ability, out _) || !target.IsValid || ability.verb == null) return false;
            LocalTargetInfo actual = ability.def.targetRequired ? target : new LocalTargetInfo(ability.pawn);
            if (ability.def.targetRequired && actual.Thing == ability.pawn && !ability.verb.targetParams.canTargetSelf) return false;
            if (actual.Thing != null && (!actual.Thing.Spawned || actual.Thing.Map != ability.pawn.Map)) return false;
            if(ApproachCasting.Applies(ability)&&!ability.verb.CanHitTarget(actual))
                return ability.verb is Verb_CastAbility verb&&ApproachCasting.Applies(ability)&&
                    ApproachCasting.ValidDistant(verb,actual,false)&&ApproachCasting.TryPosition(ability,actual,out _);
            return actual.Cell.InBounds(ability.pawn.Map) && ability.verb.ValidateTarget(actual, false) &&
                ability.verb.CanHitTarget(actual) && ability.CanApplyOn(actual);
        }

        public static int QueueGroup(Ability origin, LocalTargetInfo target)
        {
            // Only a player command fans out. Normal Ability jobs and autonomous AI
            // continue to queue one caster, so Activate cannot recursively broadcast.
            List<Ability> selected = SelectedAbilities(origin);
            int queued = 0;
            foreach (Ability ability in selected)
            {
                LocalTargetInfo actual = !ability.def.targetRequired || (origin.def.defName == "SC_KamuiTransport" && target.Thing == origin.pawn) ? new LocalTargetInfo(ability.pawn) : target;
                if (!Valid(ability, actual)) continue;
                // This is an explicit player group order. Each legal member
                // casts; automatic squad area rotation must not drop members.
                ability.QueueCastingJob(actual, LocalTargetInfo.Invalid);
                ShadowCloneAreaCoordinator.Queued(ability.pawn, ability.def.defName);
                queued++;
            }
            return queued;
        }

        internal static void DrawRange(Ability ability)
        {
            float range = ability.verb.EffectiveRange;
            if (range <= GenRadial.MaxRadialPatternRadius)
                GenDraw.DrawRadiusRing(ability.pawn.Position, range);
            else
            {
                // The stock cell pattern refuses radii above about 80 cells.
                // Its native geometric outline can show the complete grown range.
                Vector3 center = ability.pawn.Position.ToVector3Shifted();
                center.y = AltitudeLayer.MetaOverlays.AltitudeFor();
                GenDraw.DrawCircleOutline(center, range);
            }
        }
    }

    public class Command_NinjutsuGroupCast : Command_Ability
    {
        private readonly Ability origin;
        private readonly bool singleActor;
        protected override bool DoTooltip=>Find.WindowStack.FloatMenu==null;
        private List<Ability> Members(Ability art)=>singleActor?new List<Ability>{art}:NinjutsuGroupCastUtility.SelectedAbilities(art);
        public Command_NinjutsuGroupCast(Ability ability, Pawn pawn,bool singleActor=false) : base(ability, pawn)
        { origin = ability; this.singleActor=singleActor; alsoClickIfOtherInGroupClicked = false; }

        public Command_NinjutsuGroupCast(Command_Ability original) : this(original.Ability, original.Ability.pawn)
        {
            defaultLabel = original.defaultLabel; defaultDesc = original.defaultDesc;
            icon = original.icon; hotKey = original.hotKey;
        }

        public override bool GroupsWith(Gizmo other) => other is Command_NinjutsuGroupCast command &&
            command.Ability?.def == Ability?.def;
        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions=>
            NinjutsuCastLevel.Applies((origin??ability)?.def?.defName)?
                NinjutsuCastLevel.Options(origin??ability,()=>{},singleActor):base.RightClickFloatMenuOptions;
        public override void MergeWith(Gizmo other) { }
        public override bool InheritInteractionsFrom(Gizmo other) => false;

        protected override void DisabledCheck()
        {
            Ability basis = origin ?? ability;
            if (ShadowCloneRules.IsCloneAbility(basis?.def?.defName) && ShadowCloneRules.HasDismissible(basis.pawn))
            { ability = basis; disabled = false; disabledReason = null; defaultLabel = basis.def.LabelCap + NinjutsuSystem.NinjaLocalization.T("NAR_13CF78827A9F"); return; }
            if (basis?.def?.defName == "NS_WaterClone" && WaterCloneUtility.HasDismissible(basis.pawn))
            { ability = basis; disabled = false; disabledReason = null; defaultLabel = basis.def.LabelCap + NinjaLocalization.T("NAR_13CF78827A9F"); return; }
            defaultLabel = basis?.def?.LabelCap ?? defaultLabel;
            List<Ability> selected = Members(basis);
            Ability available = selected.FirstOrDefault(a => NinjutsuGroupCastUtility.Ready(a, out _));
            ability = available ?? selected.FirstOrDefault() ?? basis;
            disabled = available == null;
            disabledReason = null;
            if (disabled && ability != null) NinjutsuGroupCastUtility.Ready(ability, out disabledReason);
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            DisabledCheck();
            parms.multipleSelected = false;
            return base.GizmoOnGUI(topLeft, maxWidth, parms);
        }

        public override void ProcessInput(Event ev)
        {
            DisabledCheck();
            if (disabled || ability == null) return;
            if (ShadowCloneRules.IsCloneAbility(ability.def.defName) && ShadowCloneRules.HasDismissible(ability.pawn))
            { ShadowCloneRules.Dismiss(ability.pawn); return; }
            Ability basis = origin ?? ability;
            if (ability.def.defName == "NS_WaterClone")
            { if (WaterCloneUtility.HasDismissible(ability.pawn)) WaterCloneUtility.Dismiss(ability.pawn); else ShadowCloneCountMenu.Open(basis,singleActor); return; }
            if (ShadowCloneRules.IsCloneAbility(ability.def.defName))
            { ShadowCloneCountMenu.Open(basis,singleActor); return; }
            BeginCastTargeting();
        }

        private void BeginCastTargeting()
        {
            DisabledCheck();
            if (disabled || ability == null) return;
            Ability basis = origin ?? ability;
            if (!ability.def.targetRequired)
            { ConfirmTarget(new LocalTargetInfo(ability.pawn)); return; }
            Find.Targeter.BeginTargeting(ability.verb.targetParams,
                target => ConfirmTarget(target),
                target =>
                {
                    List<Ability> members = Members(basis);
                    foreach (Ability member in members)
                        if (NinjutsuGroupCastUtility.Ready(member, out _))
                            NinjutsuGroupCastUtility.DrawRange(member);
                    Ability preview = members.FirstOrDefault(a => NinjutsuGroupCastUtility.Valid(a, target));
                    if (preview != null) preview.verb.DrawHighlight(target);
                    else GenDraw.DrawTargetHighlight(target);
                },
                target => Members(basis).Any(a => NinjutsuGroupCastUtility.Valid(a, target)),
                ability.pawn, null, icon as Texture2D, true, null, null);
        }

        public int ConfirmTarget(LocalTargetInfo target){
            Ability art=origin??ability;
            if(!singleActor)return NinjutsuGroupCastUtility.QueueGroup(art,target);
            LocalTargetInfo actual=art.def.targetRequired?target:new LocalTargetInfo(art.pawn);
            if(!NinjutsuGroupCastUtility.Valid(art,actual))return 0;
            art.QueueCastingJob(actual,LocalTargetInfo.Invalid);
            ShadowCloneAreaCoordinator.Queued(art.pawn,art.def.defName);return 1;
        }
    }
}
