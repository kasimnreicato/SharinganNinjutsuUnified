using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public class CompAbilityEffect_GrowingGenjutsu : CompAbilityEffect_Stun
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn victim=target.Pawn;
            if(!OcularControlRules.AllowedFor(parent.pawn,victim,parent.def.defName,true)||victim?.Spawned!=true)return;
            if(OcularControlRules.IsRampageControl(victim,parent.def.defName))
            {
                OcularHostility.Apply(this,target,dest);
                if(JinchurikiHost.TryCalmRampage(victim))NinjutsuPractice.Record(parent.pawn,parent.def.defName);
                return;
            }
            if(TailedBeasts.IsUnique(victim))
            {
                if(!TailedBeastGameplay.CanControl(parent.pawn,victim,out _))return;
                OcularHostility.Apply(this,target,dest);
                if(TailedBeastGameplay.TryControl(parent.pawn,victim))OcularControlRules.Mark(victim);return;
            }
            OcularHostility.Apply(this,target,dest);
            int duration=OcularControlRules.OrdinaryDuration(parent.pawn,victim,GetDurationSeconds(victim)*60f*NinjutsuGrowth.Duration(parent.pawn,parent.def.defName));
            victim.stances?.stunner?.StunFor(duration,parent.pawn,false);
            if(victim.stances?.stunner?.Stunned==true)OcularControlRules.Mark(victim);
            NinjutsuPractice.Record(parent.pawn,parent.def.defName);
        }
    }
}
