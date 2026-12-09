using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    // This art may fail to place its target. Check resources without drawing from
    // either reservoir, and commit once only after the same target has moved.
    internal static class KamuiTransportPayment
    {
        internal const string AbilityId="SC_KamuiTransport";
        internal const float Cost=.05f;
        internal static bool CanPay(Pawn pawn,bool message=true)=>
            pawn!=null&&OcularPowerUtility.CanPay(pawn,Cost,message);
        internal static bool Commit(Pawn pawn)
        {
            if(!OcularPowerUtility.TryPay(pawn,Cost,true))return false;
            if(!NinjutsuSystem.NinjutsuStageAudio.LegacyRelease(pawn,AbilityId))DefDatabase<SoundDef>.GetNamedSilentFail("SC_SharinganActivate")?.PlayOneShot(new TargetInfo(pawn.Position,pawn.Map));
            return true;
        }
    }
}
