using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch]
    internal static class CeleTechSelfSkipCompatibility
    {
        private static readonly MethodInfo SelfSkip = FindSelfSkip();

        private static MethodInfo FindSelfSkip()
        {
            var type = AccessTools.TypeByName("CeleTech.Base.CompAbilityEffect_SelfSkip");
            return type == null ? null : AccessTools.DeclaredMethod(type, nameof(CompAbilityEffect.Apply),
                new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) });
        }

        private static bool Prepare() => SelfSkip != null;

        private static MethodBase TargetMethod() => SelfSkip;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            if (!TryPatch(code, __originalMethod))
                Log.Warning("[NinjutsuSystem] CeleTech SelfSkip compatibility skipped because its teleport/effect sequence changed.");
            return code;
        }

        private static bool TryPatch(List<CodeInstruction> code, MethodBase original)
        {
            var mapGetter = AccessTools.PropertyGetter(typeof(Thing), nameof(Thing.Map));
            var despawn = AccessTools.Method(typeof(Entity), nameof(Entity.DeSpawn), new[] { typeof(DestroyMode) });
            var respawn = AccessTools.Method(typeof(GenSpawn), nameof(GenSpawn.Spawn),
                new[] { typeof(Thing), typeof(IntVec3), typeof(Map), typeof(WipeMode) });
            var arrivalEffect = AccessTools.Method(typeof(EffecterDef), nameof(EffecterDef.Spawn),
                new[] { typeof(IntVec3), typeof(Map), typeof(float) });
            var maintainEffect = AccessTools.Method(typeof(Ability), nameof(Ability.AddEffecterToMaintain),
                new[] { typeof(Effecter), typeof(IntVec3), typeof(int), typeof(Map) });

            int despawnAt = UniqueCall(code, despawn, 0, code.Count);
            if (despawnAt < 0) return false;
            int respawnAt = UniqueCall(code, respawn, despawnAt + 1, code.Count);
            if (respawnAt < 0) return false;
            int arrivalAt = UniqueCall(code, arrivalEffect, despawnAt + 1, respawnAt);
            int maintainAt = UniqueCall(code, maintainEffect, despawnAt + 1, respawnAt);
            if (arrivalAt < 0 || maintainAt <= arrivalAt || code[maintainAt - 1].opcode != OpCodes.Ldnull)
                return false;
            int mapReadAt = UniqueCall(code, mapGetter, despawnAt + 1, arrivalAt);
            if (mapReadAt <= despawnAt + 1 || !code[mapReadAt - 1].IsLdloc() ||
                !code.Skip(mapReadAt + 1).Take(arrivalAt - mapReadAt - 1)
                    .All(i => i.opcode == OpCodes.Nop || i.opcode == OpCodes.Ldc_R4) ||
                code[mapReadAt].labels.Count != 0 || code[mapReadAt].blocks.Count != 0)
                return false;

            var body = original.GetMethodBody();
            int casterSlot = code[mapReadAt - 1].LocalIndex();
            if (body == null || casterSlot < 0 || casterSlot >= body.LocalVariables.Count ||
                despawnAt < 2 || !code[despawnAt - 2].IsLdloc() ||
                code[despawnAt - 2].LocalIndex() != casterSlot ||
                body.LocalVariables[casterSlot].LocalType != typeof(Pawn)) return false;
            int cacheAt = -1;
            for (int i = 1; i + 1 < despawnAt; i++)
            {
                if (!code[i].Calls(mapGetter) || !code[i - 1].IsLdloc() ||
                    code[i - 1].LocalIndex() != casterSlot || !code[i + 1].IsStloc()) continue;
                int slot = code[i + 1].LocalIndex();
                if (slot < 0 || slot >= body.LocalVariables.Count || body.LocalVariables[slot].LocalType != typeof(Map)) continue;
                if (cacheAt >= 0) return false;
                cacheAt = i + 1;
            }
            if (cacheAt < 0) return false;
            int mapSlot = code[cacheAt].LocalIndex();
            if (!code.Skip(maintainAt + 1).Take(respawnAt - maintainAt - 1)
                    .Any(i => i.IsLdloc() && i.LocalIndex() == mapSlot) ||
                code.Skip(cacheAt + 1).Take(respawnAt - cacheAt - 1)
                    .Any(i => i.IsStloc() && i.LocalIndex() == mapSlot))
                return false;

            // During DeSpawn/Spawn the pawn intentionally has no map. Use the
            // same map that the original method already uses for respawning.
            var load = CodeInstruction.LoadLocal(mapSlot);
            Replace(code[mapReadAt - 1], load.opcode, load.operand);
            Replace(code[mapReadAt], OpCodes.Nop, null);
            Replace(code[maintainAt - 1], load.opcode, load.operand);
            return true;
        }

        private static void Replace(CodeInstruction instruction, OpCode opcode, object operand)
        {
            // Keep the original label and exception-block metadata.
            instruction.opcode = opcode;
            instruction.operand = operand;
        }

        private static int UniqueCall(List<CodeInstruction> code, MethodInfo target, int start, int end)
        {
            if (target == null) return -1;
            int found = -1;
            for (int i = start; i < end; i++)
            {
                if (!code[i].Calls(target)) continue;
                if (found >= 0) return -1;
                found = i;
            }
            return found;
        }
    }
}
