using System;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public static class AttackTargets214
    {
        public static bool Attack(string id) => !string.IsNullOrEmpty(id)&&!ChakraAffinityUtility.IsTaijutsu(id)&&
            (NinjutsuGrowth.Attack(id)||id=="SC_Amaterasu"||id=="SC_KamuiWarp"||id=="SC_TengaiShinsei"||id=="SC_ChibakuTensei");
        static AttackTargets214()
        {
            foreach(var def in DefDatabase<AbilityDef>.AllDefsListForReading.Where(d=>NinjutsuWalls204.Ours(d)&&Attack(d.defName)))
                Configure(def);
        }
        public static void Configure(AbilityDef def)
        {
                if(def==null||!Attack(def.defName))return;
                var verb=def.verbProperties;
                // Self-buffs (e.g. charging a Rasengan in hand) retain their self-cast.
                if(verb==null||!def.targetRequired||verb.range<=0f)return;
                verb.requireLineOfSight=false;
                var target=verb.targetParams;
                if(target==null)return;
                target.canTargetLocations=target.canTargetBuildings=target.canTargetPawns=true;
                target.canTargetHumans=target.canTargetAnimals=target.canTargetMechs=true;
                target.mapObjectTargetsMustBeAutoAttackable=false;
        }
        public static void EmptyImpact(Pawn p,string ability,IntVec3 cell,float amount,DamageDef damage)
        {
            if(p?.Spawned!=true||!cell.InBounds(p.Map))return;
            foreach(var thing in cell.GetThingList(p.Map).ToList())
                if((thing is Pawn||thing is Building)&&thing!=p)
                    FiveElementUtility.Hit(thing,p,ability,NatureUtility.NatureOf(ability),damage,amount,.4f,Find.TickManager.TicksGame);
            FleckMaker.Static(cell.ToVector3Shifted(),p.Map,FleckDefOf.PsycastAreaEffect,1f);
        }
    }
}
