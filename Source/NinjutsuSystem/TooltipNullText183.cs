using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    // Keep the native lazy getter, exception handling and tooltip layout.
    // Only make its final TrimEnd safe when a book/mod getter returns null.
    [HarmonyPatch(typeof(ActiveTip),"get_FinalText")]
    public static class TooltipNullText183
    {
        public static int NullTextsHandled { get; private set; }
        public static string TrimEndOrEmpty(string text)
        {
            if(text==null){NullTextsHandled++;return string.Empty;}
            return text.TrimEnd();
        }
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo trim=AccessTools.Method(typeof(string),nameof(string.TrimEnd),Type.EmptyTypes);
            MethodInfo safe=AccessTools.Method(typeof(TooltipNullText183),nameof(TrimEndOrEmpty));
            foreach(var instruction in instructions)
            {
                if(instruction.Calls(trim)){var replacement=new CodeInstruction(instruction){opcode=OpCodes.Call,operand=safe};yield return replacement;}
                else yield return instruction;
            }
        }
    }
}
