using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class MokutonShieldProtection
    {
        [HarmonyPriority(Priority.First)]
        static void Prefix(Thing __instance,ref DamageInfo dinfo)
        {
            if(!(__instance is Pawn pawn)||!pawn.Spawned||dinfo.Amount<=0||dinfo.Def?.harmsHealth!=true||!dinfo.Def.ExternalViolenceFor(pawn)||dinfo.Instigator==pawn&&dinfo.Def!=DamageDefOf.Bomb)return;
            var shield=NinjaMapComponents225.Get<MapComponent_Mokuton>(pawn.Map).Shield(pawn);if(shield==null)return;
            float absorbed=UnityEngine.Mathf.Min(dinfo.Amount,shield.parent.HitPoints);var transferred=new DamageInfo(dinfo);transferred.SetAmount(absorbed);
            shield.parent.TakeDamage(transferred);dinfo.SetAmount(UnityEngine.Mathf.Max(0,dinfo.Amount-absorbed));
        }
    }
}
