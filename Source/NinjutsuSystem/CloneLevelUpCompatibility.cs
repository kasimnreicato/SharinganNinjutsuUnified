using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace NinjutsuSystem
{
    [HarmonyPatch]
    internal static class CloneConstructionScope
    {
        [ThreadStatic] private static int depth;
        internal static bool Active=>depth>0;
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ShadowCloneUtility),"Create");
            yield return AccessTools.Method(typeof(ShadowCloneInheritance),"CopyIdentity");
            var wood=AccessTools.TypeByName("SharinganCybernetics.WoodCloneUtility");
            if(wood!=null)foreach(var name in new[]{"SpawnClone","CopyIdentity"})
            {var method=AccessTools.Method(wood,name);if(method!=null)yield return method;}
        }
        private static void Prefix(out int __state){__state=depth;depth++;}
        private static Exception Finalizer(Exception __exception,int __state){depth=__state;return __exception;}
    }
    [HarmonyPatch]
    internal static class CloneLevelUpCompatibility
    {
        private static bool Prepare()=>AccessTools.TypeByName("LevelUp.Patcher")!=null;
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var type=AccessTools.TypeByName("LevelUp.Patcher");
            foreach(var name in new[]{"LearnPostfix","DirtyAptitudesPostfix"})
            {var method=AccessTools.Method(type,name);if(method!=null)yield return method;}
        }
        private static bool Prefix()=>!CloneConstructionScope.Active;
    }
}
