using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Optional integration: no dependency on SMYH, no asset copying and no
    // assembly searches/texture construction during a render frame.
    static class SealingHands214
    {
        delegate bool HandData(Pawn pawn,out Mesh mesh,out Material material,out float size);
        static Type handType;
        static HandData data;
        static Action<Pawn> ensureBody;
        static Func<Pawn,bool> skip,missing;
        static Func<object,Color> ensureColor;
        static IDictionary offHands;
        static bool resolved,available;
        public static bool Resolve()
        {
            if(resolved)return available;resolved=true;
            handType=AccessTools.TypeByName("ShowMeYourHands.HandDrawer");if(handType==null)return false;
            try
            {
                data=(HandData)Delegate.CreateDelegate(typeof(HandData),AccessTools.Method(handType,"TryGetAllTimeHandDrawData"));
                ensureBody=(Action<Pawn>)Delegate.CreateDelegate(typeof(Action<Pawn>),AccessTools.Method(handType,"ensurePawnBodySizeCached"));
                skip=(Func<Pawn,bool>)Delegate.CreateDelegate(typeof(Func<Pawn,bool>),AccessTools.Method(handType,"shouldSkipPawnPostDraw"));
                missing=(Func<Pawn,bool>)Delegate.CreateDelegate(typeof(Func<Pawn,bool>),AccessTools.Method(handType,"PawnIsMissingAHand"));
                var obj=Expression.Parameter(typeof(object),"comp");
                ensureColor=Expression.Lambda<Func<object,Color>>(Expression.Call(Expression.Convert(obj,handType),AccessTools.PropertyGetter(handType,"HandColor")),obj).Compile();
                var main=AccessTools.TypeByName("ShowMeYourHands.ShowMeYourHandsMain");
                offHands=AccessTools.Field(main,"offHandGraphics")?.GetValue(null) as IDictionary;
                available=data!=null&&ensureBody!=null&&ensureColor!=null&&offHands!=null;
            }
            catch(Exception e){Log.Warning("[NinjutsuSystem] Hand-seal integration unavailable: "+e.GetType().Name);}
            return available;
        }
        public static bool Casting(Pawn p)
        {
            if(p?.Spawned!=true||p.Dead||p.Downed||p.InMentalState)return false;
            string id=NinjutsuCastFeedback.CurrentAbility(p);
            if(id==null&&p.stances?.curStance is Stance_Warmup warmup&&warmup.verb is Verb_CastAbility cast)
                id=cast.Ability?.def?.defName;
            return NinjaRankUtility.IsNinjutsu(id)&&!ChakraAffinityUtility.IsTaijutsu(id);
        }
        public static bool Draw(object comp)
        {
            Pawn pawn=(comp as ThingComp)?.parent as Pawn;
            if(!available||!Casting(pawn)||skip(pawn))return false;
            ensureBody(pawn);ensureColor(comp);
            if(missing(pawn))return false;
            if(!data(pawn,out var mesh,out var main,out float size)||mesh==null||main==null)return false;
            Material off=(offHands[pawn] as Graphic)?.MatSingle??main;
            int tick=Find.TickManager.TicksGame;
            int pose=(tick/9)%4;
            float pulse=Mathf.Sin((tick%36)/36f*Mathf.PI*2f);
            float spread=(pose==1?.045f:pose==2?.10f:.065f)*size;
            Vector3 center=pawn.DrawPos+new Vector3(0,.05f,-.22f*size).RotatedBy(pawn.Rotation.AsAngle);
            Vector3 side=new Vector3(spread,0,.025f*pulse*size).RotatedBy(pawn.Rotation.AsAngle);
            float angle=pawn.Rotation.AsAngle+(pose==2?45f:pose==3?-20f:10f);
            Graphics.DrawMesh(mesh,center-side,Quaternion.AngleAxis(angle,Vector3.up),main,0);
            Graphics.DrawMesh(mesh,center+side+new Vector3(0,.001f,0),Quaternion.AngleAxis(-angle,Vector3.up),off,0);
            return true;
        }
        public static MethodBase PostDraw()=>AccessTools.Method(handType,"PostDraw");
        public static IEnumerable<MethodBase> OtherDrawMethods()=>handType.GetMethods(BindingFlags.Instance|BindingFlags.NonPublic)
            .Where(m=>m.Name=="DrawHandsOnWeapon"||m.Name=="DrawHandsOnItem");
    }
    [HarmonyPatch]
    static class SealingHandsDraw214
    {
        static bool Prepare()=>SealingHands214.Resolve();
        static MethodBase TargetMethod()=>SealingHands214.PostDraw();
        static bool Prefix(object __instance)=>!SealingHands214.Draw(__instance);
    }
    [HarmonyPatch]
    static class SealingHandsWeapon214
    {
        static bool Prepare()=>SealingHands214.Resolve();
        static IEnumerable<MethodBase> TargetMethods()=>SealingHands214.OtherDrawMethods();
        static bool Prefix(object __instance)=>!SealingHands214.Casting((__instance as ThingComp)?.parent as Pawn);
    }
}
