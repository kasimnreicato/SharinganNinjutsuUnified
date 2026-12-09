using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    internal static class TransformationRenderTreeBindings
    {
        private static readonly Action<PawnRenderer> InitializeGraphics=AccessTools.MethodDelegate<Action<PawnRenderer>>(AccessTools.Method(typeof(PawnRenderer),"EnsureGraphicsInitialized"));
        private static readonly MethodInfo MemberCopy=AccessTools.Method(typeof(object),"MemberwiseClone");
        private static readonly Dictionary<Type,FieldInfo[]> raceFields=new Dictionary<Type,FieldInfo[]>();
        internal static bool Borrowed(PawnRenderTree tree)=>tree!=null&&TransformationRenderPatch.DrawingBorrowedAppearance(tree.pawn);
        internal static void Initialize(PawnRenderer renderer,Pawn appearance)
        {
            if(renderer.renderTree.Resolved){InitializeGraphics(renderer);return;}
            // HAR caches node properties, including mutable node references, on
            // the source pawn. Keep separate lists/properties during setup, then
            // restore the real source's caches. No extra Pawn is generated.
            var saved=new List<Tuple<ThingComp,FieldInfo,object>>();
            try
            {
                foreach(var comp in appearance.AllComps.Where(c=>c.GetType().FullName=="AlienRace.AlienPartGenerator+AlienComp"||c.GetType().FullName=="AlienRace.AnimalComp"))
                {
                    var type=comp.GetType();
                    if(!raceFields.TryGetValue(type,out var fields))
                    {fields=new[]{"nodeProps","addonGraphics","addonVariants","addonColors"}.Select(n=>AccessTools.Field(type,n)).Where(f=>f!=null).ToArray();raceFields[type]=fields;}
                    foreach(var field in fields)
                    {
                        object original=field.GetValue(comp);saved.Add(Tuple.Create(comp,field,original));
                        if(!(original is IList list))continue;
                        var copy=(IList)Activator.CreateInstance(original.GetType());
                        foreach(var value in list)copy.Add(field.Name=="nodeProps"&&value!=null?MemberCopy.Invoke(value,null):value);
                        field.SetValue(comp,copy);
                    }
                }
                InitializeGraphics(renderer);
            }
            finally {for(int i=saved.Count-1;i>=0;i--)saved[i].Item2.SetValue(saved[i].Item1,saved[i].Item3);}
        }
    }
    [HarmonyPatch(typeof(PawnRenderTree),"SetTagNode")]
    internal static class TransformationTagBinding
    {
        private static readonly Action<PawnRenderTree,PawnRenderNodeTagDef,PawnRenderNode> Register=AccessTools.MethodDelegate<Action<PawnRenderTree,PawnRenderNodeTagDef,PawnRenderNode>>(AccessTools.Method(typeof(PawnRenderTree),"SetTagNode"));
        // PawnRenderNode.Init registers tags through pawn.Drawer.renderer instead
        // of its own tree. Redirect before dynamic apparel/addons are attached.
        private static bool Prefix(PawnRenderTree __instance,PawnRenderNodeTagDef __0,PawnRenderNode __1)
        {
            var owner=__1?.tree;
            if(owner==__instance||!TransformationRenderTreeBindings.Borrowed(owner))return true;
            Register(owner,__0,__1);return false;
        }
    }
    [HarmonyPatch(typeof(PawnRenderTree),"AddChild")]
    internal static class TransformationAddonBinding
    {
        // Race comps can also construct dynamic nodes against the default tree.
        private static void Prefix(PawnRenderTree __instance,PawnRenderNode __0)
        {if(__0!=null&&__0.tree!=__instance&&TransformationRenderTreeBindings.Borrowed(__instance))Bind(__0,__instance);}
        private static void Bind(PawnRenderNode node,PawnRenderTree tree)
        {node.tree=tree;if(node.children!=null)foreach(var child in node.children)if(child!=null)Bind(child,tree);}
    }
}
