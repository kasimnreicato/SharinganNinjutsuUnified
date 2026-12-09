using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    public static class PatchStartup193
    {
        public static int Failures { get; private set; }
        public static int AppliedClasses { get; private set; }
        public static void Apply(Harmony harmony,Assembly assembly)
        {
            // A failed optional integration must not prevent unrelated menus,
            // pawn generation hooks and beast registration from being installed.
            foreach(var type in assembly.GetTypes().Where(t=>t.IsDefined(typeof(HarmonyPatch),false)))
            {
                try { harmony.CreateClassProcessor(type).Patch();AppliedClasses++; }
                catch(Exception e){Failures++;Log.Error("[NinjaStartup193] Failed patch "+type.FullName+": "+e);}
            }
            Log.Message("[NinjaStartup193] "+assembly.GetName().Name+" patch classes processed; total="+AppliedClasses+", failures="+Failures);
        }
    }
}
