using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
namespace SharinganCybernetics
{
    public sealed class MapComponent_GatesParticle17Preview : MapComponent
    {
        private bool ran;
        private readonly List<Pawn> fixtures=new List<Pawn>();
        public MapComponent_GatesParticle17Preview(Map map):base(map){}
        public override void MapComponentUpdate()
        {
            if(!NinjutsuSystem.NinjaLaunchArguments216.Passed("gates-particle-test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/five-elements-qa",StringComparison.OrdinalIgnoreCase))return;
            if(ran)
            {
                // Keep only these disposable preview actors alive while taking
                // screenshots; ordinary Death Gate behavior remains unchanged.
                foreach(var p in fixtures.Where(p=>!p.Dead))
                {
                    var gate=p.health.hediffSet.hediffs.FirstOrDefault(h=>h.def.defName=="NS_EightGatesActive")?.TryGetComp<HediffComp_EightGates>();
                    if(gate!=null)AccessTools.Field(typeof(HediffComp_EightGates),"deathGateTicks").SetValue(gate,0);
                    foreach(var h in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())p.health.RemoveHediff(h);
                    var body=TaijutsuUtility.Get(p);if(body!=null)body.stamina=body.Maximum;
                }
                return;
            }
            ran=true;
            IntVec3 center=new IntVec3(map.Size.x/2,0,map.Size.z/2);
            Pawn selected=null;
            for(int gate=6;gate<=8;gate++)
            {
                var pawn=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,
                    forceGenerateNewPawn:true,forceNoGear:true,forceNoIdeo:true,canGeneratePawnRelations:false,mustBeCapableOfViolence:true));
                var cell=center+new IntVec3((gate-7)*5,0,0);
                foreach(var t in cell.GetThingList(map).ToList())if(!(t is Pawn))t.Destroy(DestroyMode.Vanish);
                map.terrainGrid.SetTerrain(cell,TerrainDefOf.Soil);GenSpawn.Spawn(pawn,cell,map);
                fixtures.Add(pawn);
                pawn.Name=new NameSingle(gate==6?"Green 6":gate==7?"Blue 7":"Red 8");pawn.drafter.Drafted=true;
                var affinity=ChakraAffinityUtility.Ensure(pawn);affinity.noChakra=false;affinity.initialized=true;affinity.primary=0;affinity.innate=new System.Collections.Generic.List<int>{0};
                ChakraUtility.Ensure(pawn);ChakraUtility.Comp(pawn).Learn("NS_EightGates",12000);
                pawn.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed("NS_EightGates"));
                var body=TaijutsuUtility.Ensure(pawn);body.endurance=10000;body.stamina=body.Maximum;
                pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive")).Severity=gate;
                EightGatesVisualUtility.Sync(pawn,gate);
                EightGatesVisualUtility.EmitVapor(pawn,gate,6);
                if(gate==7)selected=pawn;
            }
            CameraJumper.TryJumpAndSelect(selected);
            Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
            Log.Message("[GatesParticle17] Actual gates 6/7/8 open; green/blue/red native outline particles emitting; isolated map only.");
        }
    }
}
