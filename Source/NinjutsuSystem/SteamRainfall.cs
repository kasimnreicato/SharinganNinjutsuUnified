using System.Collections.Generic;
using RimWorld;
using HarmonyLib;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public class MapComponent_SteamRainfall:MapComponent
    {
        private static readonly AccessTools.FieldRef<WeatherDecider,int> Duration=AccessTools.FieldRefAccess<WeatherDecider,int>("curWeatherDuration");
        private float moisture;private int lastTick,nextRoll,nextRain,rainUntil;
        private WeatherDef previousWeather;
        private readonly Dictionary<IntVec3,int> contacts=new Dictionary<IntVec3,int>();
        public MapComponent_SteamRainfall(Map map):base(map){}
        public void Contact(IntVec3 cell)
        {
            if(cell.Roofed(map))return;
            int now=Find.TickManager.TicksGame;
            if(contacts.TryGetValue(cell,out int tick)&&now-tick<60)return;
            contacts[cell]=now;moisture=Mathf.Min(1500f,moisture+1f);
        }
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;if(now%60!=0)return;
            if(rainUntil>0&&now>=rainUntil)
            {
                rainUntil=0;
                if(map.weatherDecider.ForcedWeather==null&&map.weatherManager.curWeather?.defName=="Rain")
                {
                    WeatherDef next=previousWeather!=null&&previousWeather.rainRate<=.01f?previousWeather:WeatherDefOf.Clear;
                    map.weatherManager.TransitionTo(next);Duration(map.weatherDecider)=next.durationRange.RandomInRange;
                }
                previousWeather=null;
            }
            int elapsed=lastTick==0?60:Mathf.Max(0,now-lastTick);lastTick=now;
            moisture=Mathf.Max(0,moisture-elapsed/60f*.5f);
            if(now%600==0)contacts.Clear();
            if(now<nextRoll)return;nextRoll=now+600;
            if(now<nextRain||moisture<180f||map.weatherManager.RainRate>.01f||map.weatherDecider.ForcedWeather!=null)return;
            if(!Rand.Chance(Mathf.Lerp(.15f,.65f,Mathf.Clamp01((moisture-180f)/720f))))return;
            var rain=DefDatabase<WeatherDef>.GetNamedSilentFail("Rain");if(rain==null)return;
            previousWeather=map.weatherManager.curWeather;rainUntil=now+7500;map.weatherManager.TransitionTo(rain);Duration(map.weatherDecider)=7500;moisture*=.2f;nextRain=now+30000;
            Messages.Message(NinjaLocalization.T("NSR_Rain"),MessageTypeDefOf.NeutralEvent,false);
        }
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref moisture,"steamMoisture");Scribe_Values.Look(ref lastTick,"steamMoistureTick");Scribe_Values.Look(ref nextRoll,"steamRainRoll");Scribe_Values.Look(ref nextRain,"steamRainCooldown");Scribe_Values.Look(ref rainUntil,"steamRainUntil");Scribe_Defs.Look(ref previousWeather,"steamPreviousWeather");}
    }
    public static class RainLightning
    {
        public static bool Raining(Map map)=>map!=null&&(map.weatherManager.RainRate>.01f||map.weatherManager.curWeather?.rainRate>.01f);
        public static float Power(Map map)=>Raining(map)?1.5f:1f;
    }
}
