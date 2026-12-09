using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public static class LightningBatteryCharging
    {
        public const float EnergyPerCast=600f;
        public static int Volley(Pawn caster){int id=Find.TickManager.TicksGame^caster.thingIDNumber;return id==0?int.MinValue:id;}
        public static bool Eligible(string ability)=>ability=="NS_LightningPulse"||ability=="NS_GroundLightning"||
            ability=="NS_Chidori"||ability=="NS_Raikiri";
        public static bool IsBattery(Thing target)=>target?.TryGetComp<CompPowerBattery>()!=null;
        // True means a storage target handled the lightning: even a full or
        // disabled battery must not fall through to damage/EMP from this cast.
        public static bool TryCharge(Pawn caster,string ability,Thing target,int volley=0)
        {
            if(!Eligible(ability)||!IsBattery(target)||target.Destroyed||!target.Spawned||caster?.Spawned!=true||caster.Map!=target.Map)return false;
            if(!ElementalPressure.Touch(caster,ChakraNature.Lightning,target.Position,target.Map,60))return true;
            int key=volley==0?Volley(caster):volley;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningBatteryCharging>(target.Map)).Charge(caster,ability,key,target);
            return true;
        }
    }
    public sealed class LightningChargingRecord:IExposable
    {
        public Pawn caster;public string ability;public int volley,expires;public float delivered;
        public List<int> batteries=new List<int>();
        public void ExposeData()
        {
            Scribe_References.Look(ref caster,"caster");Scribe_Values.Look(ref ability,"ability");
            Scribe_Values.Look(ref volley,"volley");Scribe_Values.Look(ref expires,"expires");Scribe_Values.Look(ref delivered,"delivered");
            Scribe_Collections.Look(ref batteries,"batteries",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&batteries==null)batteries=new List<int>();
        }
    }
    public sealed class MapComponent_LightningBatteryCharging:MapComponent
    {
        private List<LightningChargingRecord> records=new List<LightningChargingRecord>();
        public MapComponent_LightningBatteryCharging(Map map):base(map){}
        public void Charge(Pawn caster,string ability,int volley,Thing target)
        {
            int now=Find.TickManager.TicksGame;
            records.RemoveAll(r=>r.expires<=now||r.caster==null||r.caster.Destroyed);
            var record=records.FirstOrDefault(r=>r.caster==caster&&r.ability==ability&&r.volley==volley);
            if(record==null){record=new LightningChargingRecord{caster=caster,ability=ability,volley=volley,expires=now+6000};records.Add(record);}
            if(record.batteries.Contains(target.thingIDNumber))return;
            record.batteries.Add(target.thingIDNumber);
            var battery=target.TryGetComp<CompPowerBattery>();
            float available=Mathf.Max(0f,LightningBatteryCharging.EnergyPerCast-record.delivered);
            float efficiency=battery.Props.efficiency;
            if(available<=.001f||efficiency<=0f||battery.AmountCanAccept<=0f)return;
            float input=Mathf.Min(battery.AmountCanAccept,available/efficiency);
            float before=battery.StoredEnergy;
            battery.AddEnergy(input);
            float charged=Mathf.Max(0f,battery.StoredEnergy-before);
            record.delivered+=charged;
            if(charged>.01f)
            {
                LightningArts.Spark(target.DrawPos,map,1.3f);
                MoteMaker.ThrowText(target.DrawPos,map,NinjaLocalization.T("NCT_BatteryCharge",charged),new Color(.45f,.85f,1f));
            }
        }
        public override void MapComponentTick()
        { if(Find.TickManager.TicksGame%600==0)records.RemoveAll(r=>r.expires<=Find.TickManager.TicksGame||r.caster==null||r.caster.Destroyed); }
        public override void ExposeData()
        { Scribe_Collections.Look(ref records,"lightningChargingRecords",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit&&records==null)records=new List<LightningChargingRecord>(); }
    }
}
