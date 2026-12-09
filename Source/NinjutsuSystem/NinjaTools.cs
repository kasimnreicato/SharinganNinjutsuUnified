using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class NinjaWeaponExtension : DefModExtension
    { public bool absorbsChakra, chakraInfusion;public float chakraBonus=8f; }

    [HarmonyPatch(typeof(Verb_MeleeAttackDamage),"ApplyMeleeDamageToTarget")]
    public static class NinjaWeaponHitPatch
    {
        public static void Postfix(Verb_MeleeAttackDamage __instance,LocalTargetInfo target,DamageWorker.DamageResult __result)
        {
            if(__result==null||__result.totalDamageDealt<=0f)return;
            Pawn caster=__instance.CasterPawn;
            var ext=__instance.EquipmentSource?.def?.GetModExtension<NinjaWeaponExtension>();
            if(caster==null||target.Thing==caster||ext==null)return;
            if(target.Thing is Pawn victim)ApplyHit(caster,victim,ext,__result.totalDamageDealt);
            else if(ext.absorbsChakra){float amount=MokutonInteractions.Absorb(target.Thing,Math.Min(40f,Math.Max(8f,__result.totalDamageDealt*.7f)));var c=ChakraUtility.Comp(caster);if(c!=null)c.chakra=Math.Min(c.Maximum,c.chakra+amount);}
        }
        public static float ApplyHit(Pawn caster,Pawn victim,NinjaWeaponExtension ext,float damage)
        {
            if(caster==null||victim==null||ext==null||damage<=0)return 0f;
            float absorbed=0f;
            if(ext.absorbsChakra&&!EdoTenseiUtility.InfiniteChakra(victim))
            {
                float wanted=Math.Min(40f,Math.Max(8f,damage*.7f));
                absorbed=MokutonInteractions.Construct(victim)!=null?MokutonInteractions.Absorb(victim,wanted):ChakraUtility.SpendChakra(victim,wanted);
                var chakra=ChakraUtility.Comp(caster);
                if(chakra!=null)chakra.chakra=Math.Min(chakra.Maximum,chakra.chakra+absorbed);
            }
            if(ext.chakraInfusion&&!victim.Dead&&ChakraUtility.AvailableChakra(caster)>=4f)
            {
                if(ChakraUtility.SpendChakra(caster,4f)>=3.99f)
                {
                    float ap=NinjaWeaponsCECompat.CEActive?12f:.65f;
                    victim.TakeDamage(new DamageInfo(DamageDefOf.Cut,ext.chakraBonus,ap,-1f,caster));
                }
            }
            return absorbed;
        }
    }

    public sealed class Projectile_FlashBomb : Projectile_Explosive
    {
        public static bool Affects(Pawn p)=>p!=null&&!p.Dead&&p.RaceProps.IsFlesh&&p.health?.capacities?.CapableOf(PawnCapacityDefOf.Sight)==true;
        internal static void TriggerFlash(Map map,IntVec3 center,Thing launcher)
        {
            if(map==null)return;
            foreach(var p in map.mapPawns.AllPawnsSpawned.Where(p=>Affects(p)&&p.Position.DistanceToSquared(center)<=12.25f).ToList())
            {
                if(!GenSight.LineOfSight(center,p.Position,map,true))continue;
                var def=DefDatabase<HediffDef>.GetNamedSilentFail("NS_FlashBlinded");if(def==null)continue;
                var h=p.health.hediffSet.GetFirstHediffOfDef(def)??p.health.AddHediff(def);
                var timer=h.TryGetComp<HediffComp_Disappears>();if(timer!=null)timer.ticksToDisappear=Mathf.RoundToInt(360*NinjaResearch156.FlashDuration(launcher as Pawn));
                p.stances?.stunner?.StunFor(Rand.RangeInclusive(120,180),launcher,false);
            }
            NinjaToolBursts164.Flash(center,map,launcher);
        }
        protected override void Explode()
        {
            TriggerFlash(Map,Position,launcher);
            Destroy();
        }
    }

    public sealed class CompProperties_SummoningBook : CompProperties
    { public CompProperties_SummoningBook(){compClass=typeof(CompSummoningBook);} }
    public sealed class CompSummoningBook : ThingComp,IThingHolder
    {
        private ThingOwner<Thing> contents;
        public Thing Item=>contents?.FirstOrDefault();

        public CompSummoningBook(){contents=new ThingOwner<Thing>(this,false,LookMode.Deep);}
        public ThingOwner GetDirectlyHeldThings()=>contents;
        public void GetChildHolders(List<IThingHolder> outChildren)=>ThingOwnerUtility.AppendThingHoldersFromThings(outChildren,contents);
        public bool Seal(Thing item)=>item!=null&&!item.Spawned&&item.holdingOwner==null&&Item==null&&
            (item.def.IsWeapon||item.def.IsApparel)&&contents.TryAdd(item,false);
        public override void PostExposeData()
        {
            base.PostExposeData();Scribe_Deep.Look(ref contents,"sealedEquipment",this);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&contents==null)contents=new ThingOwner<Thing>(this,false,LookMode.Deep);
        }
        public override void PostDestroy(DestroyMode mode,Map previousMap)
        {
            base.PostDestroy(mode,previousMap);
            foreach(Thing item in contents.ToList())if(!item.Destroyed)item.Destroy(DestroyMode.Vanish);
            contents.Clear();
        }
        public override string TransformLabel(string label)=>Item==null?label:label+" ["+Item.LabelCap+"]";
        public override string CompInspectStringExtra()=>Item==null?"NT_EmptyBook".Translate():"NT_SealedItem".Translate(Item.LabelCap);
        public override string GetDescriptionPart()=>CompInspectStringExtra()+"\n"+"NT_BookHelp".Translate();
        public bool Release(Pawn pawn)
        {
            Thing item=Item;
            if(item==null||pawn?.Spawned!=true||parent.MapHeld!=pawn.Map||parent.Destroyed)return false;
            Map map=pawn.Map;
            // Empty, standable cells only; do not wipe buildings, items or pawns.
            IntVec3 cell=GenRadial.RadialCellsAround(pawn.Position,4f,true).Where(c=>
                c.InBounds(map)&&c.Standable(map)&&!c.Fogged(map)&&c.GetEdifice(map)==null&&c.GetFirstPawn(map)==null&&c.GetItemCount(map)==0&&
                GenSpawn.CanSpawnAt(item.def,c,map)&&!c.GetThingList(map).Any(t=>GenSpawn.SpawningWipes(item.def,t.def))).DefaultIfEmpty(IntVec3.Invalid).First();
            if(!cell.IsValid)return false;
            contents.Remove(item);
            try
            {
                GenSpawn.Spawn(item,cell,map,WipeMode.Vanish);
                if(!item.Spawned||item.Destroyed)throw new InvalidOperationException("Summoned item could not spawn.");
                item.SetForbidden(false,false);
            }
            catch(Exception e)
            {
                if(!item.Destroyed){if(item.Spawned)item.DeSpawn();contents.TryAdd(item,false);}
                Log.Warning("[NinjutsuSystem] Summoning book preserved: "+e.Message);return false;
            }
            // Only a confirmed delivery consumes the book.
            parent.Destroy(DestroyMode.Vanish);
            FleckMaker.ThrowSmoke(cell.ToVector3Shifted(),map,1.2f);
            return true;
        }
    }
    public sealed class CompProperties_UseSummoningBook : CompProperties_UseEffect
    { public CompProperties_UseSummoningBook(){compClass=typeof(CompUseEffect_SummoningBook);} }
    public sealed class CompUseEffect_SummoningBook : CompUseEffect
    {
        public override AcceptanceReport CanBeUsedBy(Pawn p)=>parent.TryGetComp<CompSummoningBook>()?.Item!=null?(AcceptanceReport)true:"NT_EmptyBook".Translate().ToString();
        public override void DoEffect(Pawn usedBy)
        {
            if(parent.TryGetComp<CompSummoningBook>()?.Release(usedBy)!=true)
                Messages.Message("NT_NoSummonSpace".Translate(),usedBy,MessageTypeDefOf.RejectInput,false);
        }
    }
    public sealed class StatPart_SealedEquipmentValue : StatPart
    {
        public override void TransformValue(StatRequest req,ref float val)
        { Thing item=req.Thing?.TryGetComp<CompSummoningBook>()?.Item;if(item!=null)val+=item.MarketValue; }
        public override string ExplanationPart(StatRequest req)
        { Thing item=req.Thing?.TryGetComp<CompSummoningBook>()?.Item;return item==null?null:"NT_SealedValue".Translate(item.MarketValue); }
    }
    [StaticConstructorOnStartup]
    public static class SummoningBookBootstrap
    {
        static SummoningBookBootstrap()
        {
            if(StatDefOf.MarketValue.parts==null)StatDefOf.MarketValue.parts=new List<StatPart>();
            if(!StatDefOf.MarketValue.parts.OfType<StatPart_SealedEquipmentValue>().Any())
                StatDefOf.MarketValue.parts.Add(new StatPart_SealedEquipmentValue{parentStat=StatDefOf.MarketValue,priority=9999});
        }
    }
}

