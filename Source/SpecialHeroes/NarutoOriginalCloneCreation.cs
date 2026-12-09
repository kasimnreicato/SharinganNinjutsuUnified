using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace NinjaSpecialHeroes
{
    [HarmonyPatch]
    internal static class NarutoOriginalCloneCreation
    {
        private static MethodBase TargetMethod()=>AccessTools.Method(typeof(ChakraUtility).Assembly.GetType("NinjutsuSystem.ShadowCloneUtility",true),"Create");
        private static PawnKindDef CloneKind(Pawn source)=>source is Pawn_NarutoOriginal?PawnKindDefOf.Colonist:source.kindDef;
        // The original has a permanent custom race. Its summoned clones must use the
        // existing temporary-clone pipeline with an ordinary Pawn body, never another
        // immortal original, another private Kurama, or a copied hero controller.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field=AccessTools.Field(typeof(Pawn),nameof(Pawn.kindDef));
            var replacement=AccessTools.Method(typeof(NarutoOriginalCloneCreation),nameof(CloneKind));
            int changed=0;
            foreach(var instruction in instructions)
            {
                if(instruction.LoadsField(field))
                {instruction.opcode=OpCodes.Call;instruction.operand=replacement;changed++;}
                yield return instruction;
            }
            if(changed!=1)throw new InvalidOperationException("Expected exactly one source-kind read in the native temporary-clone factory");
        }
    }
}
