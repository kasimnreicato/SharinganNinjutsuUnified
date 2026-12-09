using System;
using HarmonyLib;
using UnityEngine;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    [HarmonyPatch(typeof(IncidentWorker_Raid), nameof(IncidentWorker_Raid.TryGenerateRaidInfo))]
    public static class NinjaClanRaids
    {
        [ThreadStatic] private static IncidentParms raid;

        private static void Prefix(IncidentParms parms, out IncidentParms __state)
        {
            __state = raid;
            raid = parms;
        }

        private static Exception Finalizer(IncidentParms __state, Exception __exception)
        {
            raid = __state;
            return __exception;
        }

        internal static float Strength(float points) => Mathf.InverseLerp(600f, 5000f, points);

        internal static float Strength(Pawn pawn) =>
            raid?.faction != null && raid.faction == pawn.Faction && pawn.Faction != Faction.OfPlayer &&
            (Faction.OfPlayer == null || pawn.Faction.HostileTo(Faction.OfPlayer))
                ? Strength(raid.points)
                : 0f;
    }
}