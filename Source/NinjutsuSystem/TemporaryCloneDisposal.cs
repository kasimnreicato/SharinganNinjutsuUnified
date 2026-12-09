using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public sealed class GameComponent_TemporaryCloneDisposal:GameComponent
    {
        // Runtime IDs only; never retain a dismissed Pawn in our own save data.
        internal readonly HashSet<int> released=new HashSet<int>();
        private bool sweepPending=true;
        public GameComponent_TemporaryCloneDisposal(Game game){}
        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(() =>
        {
            foreach (var pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (!CloneCreationRules.IsWoodClone(pawn) || pawn.relations == null) continue;
                foreach (var relation in pawn.relations.DirectRelations.Where(r => CloneSocialPolicy.Romantic(r.def)).ToArray())
                    pawn.relations.RemoveDirectRelation(relation.def, relation.otherPawn);
            }
        });

        public override void GameComponentUpdate()
        {
            if(!sweepPending||Scribe.mode!=LoadSaveMode.Inactive||Current.ProgramState!=ProgramState.Playing||Find.WorldPawns==null)return;
            sweepPending=false;
            foreach(var pawn in Find.WorldPawns.AllPawnsAliveOrDead.Where(TemporaryCloneDisposal.Released).ToArray())TemporaryCloneDisposal.Forget(pawn);
        }
    }
    internal static class TemporaryCloneDisposal
    {
        private static readonly HashSet<int> removing=new HashSet<int>();
        private static GameComponent_TemporaryCloneDisposal State=>Current.Game?.GetComponent<GameComponent_TemporaryCloneDisposal>();
        internal static bool Released(Pawn pawn)=>pawn!=null&&(pawn.Destroyed||pawn.Discarded)&&
            (State?.released.Contains(pawn.thingIDNumber)==true||CloneCreationRules.IsTemporaryClone(pawn));
        internal static void Forget(Pawn pawn)
        {
            if(pawn==null||!pawn.Destroyed||!removing.Add(pawn.thingIDNumber))return;
            try
            {
                State?.released.Add(pawn.thingIDNumber);
                var world=Find.WorldPawns;
                if(world?.Contains(pawn)==true)world.RemovePawn(pawn);
                if(!pawn.Discarded)pawn.Discard(true);
                Find.ColonistBar?.MarkColonistsDirty();
            }
            finally {removing.Remove(pawn.thingIDNumber);}
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Destroy))]
    internal static class TemporaryCloneDestroyDisposal
    {
        [HarmonyPriority(Priority.First+50)]
        private static void Prefix(Pawn __instance,out bool __state)
        {
            __state=!__instance.Destroyed&&CloneCreationRules.IsTemporaryClone(__instance);
            if(!__state)return;
            CloneTrainingPoints.Settle(__instance);
            var marker=__instance.health?.hediffSet?.hediffs.Select(h=>h.TryGetComp<HediffComp_ShadowClone>()).FirstOrDefault(c=>c!=null);
            if(marker==null)return;
            // Covers both the normal dissolve command and external destruction.
            // Record the location before vanilla detaches the pawn from its map.
            var map=__instance.MapHeld;var cell=__instance.PositionHeld;
            marker.SettleChakra(false);marker.DestroyLinkedGear();marker.ReleaseRealGear(map,cell);
        }
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn __instance,bool __state)
        {if(__state&&__instance.Destroyed)TemporaryCloneDisposal.Forget(__instance);}
    }
    [HarmonyPatch(typeof(RimWorld.Planet.WorldPawns),nameof(RimWorld.Planet.WorldPawns.PassToWorld))]
    internal static class TemporaryCloneWorldRegistration
    {private static bool Prefix(Pawn pawn)=>!TemporaryCloneDisposal.Released(pawn);}

    [HarmonyPatch]
    internal static class TemporaryCloneCharacterEditorLists
    {
        private static readonly Type Tool=AccessTools.TypeByName("CharacterEditor.PawnxTool");
        private static readonly Type Block=AccessTools.TypeByName("CharacterEditor.CEditor+EditorUI+BlockPawnList");
        private static bool Prepare()=>Tool!=null;
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var get=AccessTools.Method(Tool,"GetPawnList");if(get!=null)yield return get;
            var cached=Block==null?null:AccessTools.PropertyGetter(Block,"ListOfPawns");if(cached!=null)yield return cached;
        }
        private static void Postfix(List<Pawn> __result)
        {
            // Includes an editor list that was opened before the clone dissolved.
            // Other living/dead real pawns remain available to the editor.
            __result?.RemoveAll(TemporaryCloneDisposal.Released);
        }
    }
}
