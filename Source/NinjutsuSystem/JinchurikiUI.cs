using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Gizmo_TailedBeastReservoir : Gizmo
    {
        private readonly Pawn pawn;
        private static readonly Texture2D Energy=SolidColorMaterials.NewSolidColorTexture(new Color(.9f,.36f,.08f));
        private static readonly Texture2D Rage=SolidColorMaterials.NewSolidColorTexture(new Color(.85f,.05f,.1f));
        private static readonly Texture2D Empty=SolidColorMaterials.NewSolidColorTexture(new Color(.08f,.08f,.08f));
        public Gizmo_TailedBeastReservoir(Pawn pawn){this.pawn=pawn;Order=90;}
        public override float GetWidth(float maxWidth)=>240;
        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            var r=JinchurikiHost.Record(pawn);if(r==null)return new GizmoResult(GizmoState.Clear);
            var s=r.reservoir;var p=BeastHostProfiles.Get(r.tails);
            Rect rect=new Rect(topLeft.x,topLeft.y,240,75);Widgets.DrawWindowBackground(rect);
            Text.Font=GameFont.Tiny;Text.Anchor=TextAnchor.MiddleCenter;
            Rect first=new Rect(rect.x+7,rect.y+6,226,28),second=new Rect(rect.x+7,rect.y+40,226,26);
            float sharedEnergy=JinchurikiChakraPool.Current(pawn),capacity=JinchurikiChakraPool.Capacity(pawn);
            Widgets.FillableBar(first,capacity>0?sharedEnergy/capacity:0,Energy,Empty,false);
            Widgets.Label(first,NinjaLocalization.T("NBH_EnergyBar",sharedEnergy,capacity));
            Widgets.FillableBar(second,s.rage/100,Rage,Empty,false);
            Widgets.Label(second,s.rampaging?NinjaLocalization.T("NBH_RageActiveBar",s.RampageTails,s.rage):NinjaLocalization.T("NBH_RageBar",s.rage));
            Text.Anchor=TextAnchor.UpperLeft;Text.Font=GameFont.Small;
            NinjaTooltip167.Region(rect,JinchurikiHost.Description(pawn));
            return new GizmoResult(GizmoState.Clear);
        }
    }
    public static class JinchurikiCommands
    {
        private static Texture2D Icon(Pawn pawn,string key=null)
        {
            if(key!=null){var custom=ContentFinder<Texture2D>.Get("UI/Abilities/Custom168/"+key,false);if(custom!=null)return custom;}
            string path=JinchurikiHost.Record(pawn)?.beast?.kindDef?.lifeStages?.FirstOrDefault()?.bodyGraphicData?.texPath;
            return ContentFinder<Texture2D>.Get(string.IsNullOrEmpty(path)?"UI/Abilities/Rinnegan":path+"_south");
        }
        private static Command_Action Action(Pawn pawn,string key,System.Action action) => new Command_Action
        {
            defaultLabel=NinjaLocalization.T(key),defaultDesc=NinjaLocalization.T(key+"Help"),
            icon=Icon(pawn,key),action=action
        };
        private static TargetingParameters Targets(bool pawnOnly=false) => new TargetingParameters
            { canTargetPawns=true,canTargetBuildings=!pawnOnly,canTargetLocations=!pawnOnly,canTargetSelf=false };

        private static void OpenBindings(Pawn pawn)
        {
            bool canSwitch=JinchurikiHost.CanChangeSelection(pawn);
            var current=JinchurikiHost.Record(pawn);
            var options=new List<FloatMenuOption>();
            foreach(var record in JinchurikiHost.Records(pawn))
            {
                string name=JinchurikiHost.BindingLabel(pawn,record);
                int stage=record.reservoir.bond.Stage;
                string bond=NinjaLocalization.T(stage==2?"NBB_BondName":stage==1?"NBB_RecognitionName":"NBB_Untrusted");
                string label=NinjaLocalization.T("NBH_BindingOption",name,bond);
                if(record==current)label=NinjaLocalization.T("NBH_CurrentBinding",label);
                var option=new FloatMenuOption(label,()=>
                {
                    if(pawn.Faction==Faction.OfPlayer&&!JinchurikiHost.Select(pawn,record))
                        Messages.Message(NinjaLocalization.T("NBH_CannotSwitch"),pawn,MessageTypeDefOf.RejectInput,false);
                });
                if(!canSwitch&&record!=current)
                {
                    option.Disabled=true;
                    option.tooltip=NinjaTooltip167.Signal(NinjaLocalization.T("NBH_CannotSwitch"));
                }
                options.Add(option);
            }
            if(options.Count>0)Find.WindowStack.Add(new FloatMenu(options));
        }

        public static IEnumerable<Gizmo> For(Pawn pawn)
        {
            var r=JinchurikiHost.Record(pawn);if(r==null||pawn.Faction!=Faction.OfPlayer)yield break;
            if(pawn.Dead||r.reservoir.rampaging||pawn.InMentalState)yield break;
            if(JinchurikiHost.Records(pawn).Skip(1).Any())
            {
                yield return new Command_Action
                {
                    defaultLabel=NinjaLocalization.T("NBH_SelectBinding",JinchurikiHost.BindingLabel(pawn,r)),
                    defaultDesc=NinjaLocalization.T("NBH_SelectBindingHelp"),
                    icon=Icon(pawn),action=()=>OpenBindings(pawn)
                };
            }
            var s=r.reservoir;var p=BeastHostProfiles.Get(r.tails);int now=Find.TickManager.TicksGame;
            var borrow=new Command_Toggle
            {
                defaultLabel=NinjaLocalization.T("NBH_Borrow"),defaultDesc=NinjaLocalization.T("NBH_BorrowHelp"),
                icon=Icon(pawn),isActive=()=>s.borrowing,
                toggleAction=()=>JinchurikiHost.TryToggleBorrowing(pawn)
            };
            if(s.bond.CloakStage<1)borrow.Disable(NinjaLocalization.T("NBB_EarlyLocked"));
            else if(s.bond.mode!=BeastChakraMode.Off||s.bond.Transitioning)borrow.Disable(NinjaLocalization.T("NBB_BorrowInMode"));
            else if(!s.borrowing&&(s.PairedAvailable<=0f||JinchurikiHost.Suppressed(pawn)))borrow.Disable(NinjaLocalization.T("NBH_NotReady"));
            yield return borrow;
            System.Action<int> targetBomb=shots=>Find.Targeter.BeginTargeting(Targets(),target=>
            {
                if(!JinchurikiHost.BeginBombShots(pawn,target,shots))Messages.Message(NinjaLocalization.T("NBH_BombFailed",BeastBombTuning.MinimumDistance(p.BombRadius)),pawn,MessageTypeDefOf.RejectInput,false);
            },target=>
            {
                Vector3 center=pawn.Position.ToVector3Shifted();center.y=AltitudeLayer.MetaOverlays.AltitudeFor();
                GenDraw.DrawCircleOutline(center,BeastBombTuning.Range);
                GenDraw.DrawCircleOutline(center,BeastBombTuning.MinimumDistance(p.BombRadius));
                GenDraw.DrawTargetHighlight(target);
            },target=>JinchurikiHost.CanTargetBomb(pawn,target),pawn,null,Icon(pawn),true,null,null);
            var bomb=Action(pawn,r.tails==9?"NBH_Bomb":p.Volley>1?"NBH_BombVolley":"NBH_Bomb",()=>
            {
                if(r.tails==9)Find.WindowStack.Add(new FloatMenu(BeastBombTuning.FireModes(r.tails).Select(count=>
                    new FloatMenuOption(NinjaLocalization.T(count==1?"NCP_BombSingle":"NCP_BombBurst"),()=>targetBomb(count))).ToList()));
                else targetBomb(p.Volley);
            });
            if(r.tails==9)bomb.defaultDesc=NinjaLocalization.T("NCP_BombChoiceHelp");
            if(!BeastBondGameplay.CanBomb(pawn))bomb.Disable(NinjaLocalization.T("NBB_BombLocked"));
            else if(!JinchurikiHost.Ready(pawn)||now<s.nextBombTick||s.queuedBombs>0||s.PairedAvailable<p.BombCost)bomb.Disable(NinjaLocalization.T("NBH_NotReady"));
            yield return bomb;
            Command signature=BeastSignatureSkills.CommandFor(pawn,r,Icon(pawn));
            if(signature!=null)yield return signature;
            if(r.tails==8)
            {
                var tail=Action(pawn,"NBH_ShedTail",()=>JinchurikiHost.ShedTail(pawn));
                if(!JinchurikiHost.Ready(pawn)||s.tailCharges<1||s.PairedAvailable<160||now<s.nextSpecialTick||
                    !pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(i=>!i.IsPermanent()))tail.Disable(NinjaLocalization.T("NBH_NotReady"));
                yield return tail;
            }
            if(r.tails==9)
            {
                var sense=Action(pawn,"NBH_Sense",()=>JinchurikiHost.Sense(pawn));
                if(s.bond.mode==BeastChakraMode.Off)sense.Disable(NinjaLocalization.T("NBB_RequireMode"));
                yield return sense;
            }
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    public static class JinchurikiGizmoPatch
    {
        public static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result)
        { var commands=JinchurikiCommands.For(__instance).Concat(BeastBondGameplay.Commands(__instance)).OfType<Command>().ToList();
          if(commands.Count>0)__result=__result.Concat(new[]{new Command_CompactNinjutsuMenu("Beast",commands)}); }
    }
    [HarmonyPatch(typeof(HediffComp_ChakraAffinity),nameof(HediffComp_ChakraAffinity.Knows))]
    public static class JinchurikiWindKnowledgePatch
    {
        public static void Postfix(HediffComp_ChakraAffinity __instance,ChakraNature nature,ref bool __result)
        { if(nature==ChakraNature.Wind&&!__instance.HasNoChakra&&JinchurikiHost.Record(__instance.parent.pawn)?.tails==7)__result=true; }
    }
}

