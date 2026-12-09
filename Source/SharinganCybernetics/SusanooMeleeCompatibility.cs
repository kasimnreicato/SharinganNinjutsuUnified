using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // CE derives directly from Verb_MeleeAttack and overrides both casting and damage.
    // Resolve it optionally so installs without CE keep the native pipeline.
    internal static class SusanooMeleeCompatibility
    {
        internal static readonly Type CEType=AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
        private static readonly MethodInfo CEPackets=CEType==null?null:AccessTools.Method(CEType,"DamageInfosToApply",new[]{typeof(LocalTargetInfo),typeof(bool)});
        private static readonly FieldInfo CECritical=CEType==null?null:AccessTools.Field(CEType,"isCrit");
        private static readonly PropertyInfo CELastVerb=CEType==null?null:AccessTools.Property(CEType,"LastAttackVerb");
        internal static bool IsCE(Verb verb)=>CEType?.IsInstanceOfType(verb)==true&&CEPackets!=null&&CECritical!=null;
        internal static bool Supported(Verb verb)=>verb is Verb_MeleeAttackDamage||IsCE(verb);
        internal static IEnumerable<MethodBase> Methods(Type native,string name,Type[] args)
        {
            yield return AccessTools.Method(native,name,args);
            if(CEType!=null)
            {
                var method=AccessTools.DeclaredMethod(CEType,name,args);
                if(method!=null)yield return method;
            }
        }
        internal static IEnumerable<DamageInfo> Packets(Verb_MeleeAttack verb,LocalTargetInfo target)
        {
            try{return (IEnumerable<DamageInfo>)CEPackets.Invoke(verb,new object[]{target,(bool)CECritical.GetValue(verb)});}
            finally{CECritical.SetValue(verb,false);}
        }
        internal static IDisposable DamageContext(Verb_MeleeAttack verb)=>new Context(verb);
        private sealed class Context:IDisposable
        {
            private readonly object previous;private readonly bool active;
            internal Context(Verb_MeleeAttack verb)
            {active=IsCE(verb)&&CELastVerb?.GetSetMethod(true)!=null;if(active){previous=CELastVerb.GetValue(null,null);CELastVerb.SetValue(null,verb,null);}}
            public void Dispose(){if(active)CELastVerb.SetValue(null,previous,null);}
        }
    }

    [HarmonyPatch]
    internal static class SusanooCECriticalTargetPatch
    {
        private static readonly MethodInfo ColonyMech=AccessTools.PropertyGetter(typeof(Pawn),"IsColonyMech");
        private static readonly Func<Pawn,bool> NativeColonyMech=ColonyMech==null?null:AccessTools.MethodDelegate<Func<Pawn,bool>>(ColonyMech);
        private static readonly MethodInfo Flesh=AccessTools.PropertyGetter(typeof(RaceProperties),"IsFlesh");
        private static readonly Func<RaceProperties,bool> NativeFlesh=Flesh==null?null:AccessTools.MethodDelegate<Func<RaceProperties,bool>>(Flesh);
        private static bool Prepare()=>SusanooMeleeCompatibility.CEType!=null&&NativeColonyMech!=null;
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(SusanooMeleeCompatibility.CEType,"TryCastShot");
            var packets=AccessTools.Method(SusanooMeleeCompatibility.CEType,"DamageInfosToApply",new[]{typeof(LocalTargetInfo),typeof(bool)});
            var iterator=packets?.GetCustomAttribute<IteratorStateMachineAttribute>()?.StateMachineType;
            var move=iterator==null?null:AccessTools.Method(iterator,"MoveNext");
            if(move!=null&&NativeFlesh!=null)yield return move;
        }
        private static bool IsColonyMech(Pawn pawn)
        {
            // CE 1.7's critical-hit XP branch also runs against buildings, where defender is null.
            // Limit the compatibility correction to our active Susanoo swing.
            if(pawn==null&&SusanooDeferredMelee.Current?.strike!=null)return false;
            return NativeColonyMech(pawn);
        }
        private static bool IsFlesh(RaceProperties race)
        {
            // Buildings have no race; a blunt critical hit must not add biological stun damage.
            if(race==null&&SusanooDeferredMelee.Current?.strike!=null)return false;
            return NativeFlesh(race);
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var replacement=AccessTools.Method(typeof(SusanooCECriticalTargetPatch),nameof(IsColonyMech));
            var fleshReplacement=AccessTools.Method(typeof(SusanooCECriticalTargetPatch),nameof(IsFlesh));
            foreach(var code in instructions)
            {
                if(code.Calls(ColonyMech)){code.opcode=OpCodes.Call;code.operand=replacement;}
                else if(Flesh!=null&&code.Calls(Flesh)){code.opcode=OpCodes.Call;code.operand=fleshReplacement;}
                yield return code;
            }
        }
    }
}
