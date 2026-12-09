using System;
using System.Collections.Generic;
using HarmonyLib;
using NinjutsuSystem;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    // Native Water() leaves a 1500-tick field. Fluid casts instead keep a
    // short lease while visible water still covers the cell. Track only our
    // own writes; a later legacy water-wall/ability write must remain intact.
    public sealed class FluidWaterPressure:MapComponent
    {
        struct Lease {internal ElementalPressureRecord record;internal Pawn caster;internal int expiry;internal float strength;}
        readonly Dictionary<IntVec3,Lease> leases=new Dictionary<IntVec3,Lease>();
        readonly List<IntVec3> expired=new List<IntVec3>();
        static readonly System.Reflection.FieldInfo index=AccessTools.Field(typeof(MapComponent_ElementalPressure),"index");
        Dictionary<IntVec3,ElementalPressureRecord> Records=>(Dictionary<IntVec3,ElementalPressureRecord>)index.GetValue((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)));
        public FluidWaterPressure(Map map):base(map){}
        internal static void Install()
        {
            var method=AccessTools.DeclaredMethod(typeof(MapComponent_ElementalPressure),"SteamContact",new[]{typeof(ChakraNature),typeof(IntVec3)})??throw new MissingMethodException("MapComponent_ElementalPressure.SteamContact");
            new Harmony("codex.ninjavfx.water.pressure").Patch(method,prefix:new HarmonyMethod(typeof(FluidWaterPressure),nameof(BeforeSteam)));
        }
        static void BeforeSteam(MapComponent_ElementalPressure __instance,IntVec3 cell)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<FluidWaterPressure>(__instance.map)).ReleaseDryAt(cell);
        internal void Track(Pawn caster,IntVec3 cell,int now)
        {
            if(!Records.TryGetValue(cell,out var record)||record.nature!=ChakraNature.Water||record.caster!=caster||record.expires!=now+1500)return;
            record.expires=now+15;
            leases[cell]=new Lease{record=record,caster=caster,expiry=record.expires,strength=record.strength};
        }
        bool Matches(IntVec3 cell,Lease lease)=>Records.TryGetValue(cell,out var record)&&ReferenceEquals(record,lease.record)&&record.nature==ChakraNature.Water&&record.caster==lease.caster&&record.expires==lease.expiry&&record.strength==lease.strength;
        internal void ReleaseDryAt(IntVec3 cell)
        {
            if(!leases.TryGetValue(cell,out var lease))return;
            if(!Matches(cell,lease)){leases.Remove(cell);return;}
            if((global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(map)).Conductive(cell))return;
            lease.record.expires=Math.Min(lease.record.expires,Find.TickManager.TicksGame);leases.Remove(cell);
        }
        internal void ReleaseDry()
        {
            expired.Clear();foreach(var item in leases)
            {
                if(!Matches(item.Key,item.Value)||item.Value.expiry<=Find.TickManager.TicksGame){expired.Add(item.Key);continue;}
                if(!(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(map)).Conductive(item.Key)){item.Value.record.expires=Find.TickManager.TicksGame;expired.Add(item.Key);}
            }
            foreach(var cell in expired)leases.Remove(cell);
        }
        public override void MapComponentTick(){if(leases.Count>0&&Find.TickManager.TicksGame%120==0)ReleaseDry();}
    }
}
