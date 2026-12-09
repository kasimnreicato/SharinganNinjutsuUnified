using System;using System.Collections.Generic;using System.Linq;using System.Reflection;using System.Reflection.Emit;using HarmonyLib;using RimWorld;using Verse;
namespace NinjutsuSystem {
 [HarmonyPatch(typeof(Pawn_InventoryTracker),"get_FirstUnloadableThing")]
 public static class CarryKeepInventory179 {
  static readonly FieldInfo PawnField=AccessTools.Field(typeof(Pawn_InventoryTracker),"pawn");
  static readonly FieldInfo KeepField=AccessTools.Field(typeof(Pawn_InventoryTracker),"tmpItemsToKeep");
  public static void AddKeep(Pawn pawn,List<ThingDefCount> keep){
   if(pawn?.IsColonistPlayerControlled!=true||keep==null)return;
   var layout=GameComponent_CommandDeck163.Current?.layouts.FirstOrDefault(l=>l.pawn==pawn);if(layout==null)return;
   foreach(var e in InventoryLoadout163.Items(layout).Where(e=>e?.Def!=null&&e.count>0)){
    int elsewhere=NinjaInventoryTools.Held(pawn).Where(t=>t.def==e.Def&&t.holdingOwner!=pawn.inventory.innerContainer).Sum(t=>t.stackCount);
    int count=Math.Max(0,e.count-elsewhere);int at=keep.FindIndex(k=>k.ThingDef==e.Def);
    if(at<0)keep.Add(new ThingDefCount(e.Def,count));else keep[at]=new ThingDefCount(e.Def,Math.Max(keep[at].Count,count));
   }
  }
  public static bool PackableFood(Thing food,Pawn pawn,bool checkMass){
   var layout=GameComponent_CommandDeck163.Current?.layouts.FirstOrDefault(l=>l.pawn==pawn);
   if(layout!=null&&InventoryLoadout163.Target(layout,food.def.defName)>0)return false;
   return JobGiver_PackFood.IsGoodPackableFoodFor(food,pawn,checkMass);
  }
  public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
   bool added=false;
   foreach(var code in instructions){
    var method=code.operand as MethodInfo;
    if(!added&&method?.Name=="GetEnumerator"&&(method.DeclaringType==typeof(ThingOwner<Thing>)||method.DeclaringType==typeof(ThingOwner))){
     added=true;var first=new CodeInstruction(OpCodes.Ldarg_0);first.labels.AddRange(code.labels);code.labels.Clear();yield return first;
     yield return new CodeInstruction(OpCodes.Ldfld,PawnField);yield return new CodeInstruction(OpCodes.Ldsfld,KeepField);
     yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(CarryKeepInventory179),nameof(AddKeep)));
    }
    if(method?.DeclaringType==typeof(JobGiver_PackFood)&&method.Name=="IsGoodPackableFoodFor")code.operand=AccessTools.Method(typeof(CarryKeepInventory179),nameof(PackableFood));
    yield return code;
   }
  }
 }
}
