using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public class MapComponent_WaterWallDiagnostics:MapComponent
    {
        private bool ran;private float ready=-1;
        public MapComponent_WaterWallDiagnostics(Map map):base(map){}
        public override void MapComponentUpdate()
        {
            if(ran||Find.CurrentMap!=map||!NinjutsuSystem.NinjaLaunchArguments216.Passed("waterwall-test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/five-elements-qa",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+3;return;}if(Time.realtimeSinceStartup<ready)return;
            ran=true;Find.TickManager.Pause();Building_WaterWall wall=null;
            try
            {
                IntVec3 diagonal=new IntVec3(1,0,1);
                IntVec3 cell=GenRadial.RadialCellsAround(map.Center,12,true).First(c=>c.InBounds(map)&&c.Standable(map)&&!FiveElementUtility.IsConductive(c,map)&&c.GetFirstPawn(map)==null&&c.GetFirstBuilding(map)==null&&
                    (c+diagonal).InBounds(map)&&(c+diagonal).Standable(map)&&(c+diagonal).GetFirstBuilding(map)==null&&(c+diagonal).GetFirstPawn(map)==null);
                var pressure=map.GetComponent<MapComponent_ElementalPressure>();
                wall=(Building_WaterWall)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_WaterWallSegment"));
                wall.SetupElement(null,200);wall.SetupVisual(cell.ToVector3Shifted(),45,1);
                GenSpawn.Spawn(wall,cell,map);
                Check(pressure.HasWater(cell),"spawn registers water pressure immediately");
                Check(FiveElementUtility.IsConductive(cell,map),"wall is a lightning conductor on dry terrain");
                var next=(Building_WaterWall)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_WaterWallSegment"));next.SetupElement(null,200);
                GenSpawn.Spawn(next,cell+diagonal,map);
                bool linked=FiveElementUtility.ConductionNeighbors(cell,map).Contains(cell+diagonal);
                next.Destroy(DestroyMode.Vanish);
                Check(linked,"lightning follows diagonally oriented water wall segments");
                Check(!pressure.Touch(null,ChakraNature.Fire,cell,10,100)&&wall.Spawned,"weak fire cannot pass wall");
                Check(map.GetComponent<MapComponent_ElementalSteam>().Contains(cell),"fire touching water creates steam even when blocked");
                Check(pressure.Touch(null,ChakraNature.Fire,cell,10,1000)&&wall.Destroyed,"strong fire evaporates physical wall");
                Check(!pressure.HasWater(cell),"evaporation leaves no invisible water field");
                wall=(Building_WaterWall)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_WaterWallSegment"));wall.SetupElement(null,2000);
                GenSpawn.Spawn(wall,cell,map);
                var fire=(Fire)GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Fire),cell,map);fire.fireSize=.5f;
                Check(FiveElementUtility.Extinguish(cell,map,null,2000)&&fire.Destroyed,"water extinguishes actual native fire");
                wall.Destroy(DestroyMode.Vanish);
                Check(!pressure.HasWater(cell),"wall removal clears its pressure record");
                Check(!FiveElementUtility.IsConductive(cell,map),"removed wall no longer conducts on dry ground");
                TestSteam(pressure,cell);
                TestContinuousStream(pressure,cell);
                Log.Message("[WaterWallTest] COMPLETE");
            }
            catch(Exception e){Log.Error("[WaterWallTest] EXCEPTION "+e);}
            finally{if(wall?.Spawned==true)wall.Destroy(DestroyMode.Vanish);}
        }
        private static void Check(bool ok,string name){if(ok)Log.Message("[WaterWallTest] PASS "+name);else Log.Error("[WaterWallTest] FAIL "+name);}
        private void TestSteam(MapComponent_ElementalPressure pressure,IntVec3 first)
        {
            var extent=new ElementalSteamCloud{center=first,min=first,max=first};
            Check(extent.Radius==18f,"one-cell collision produces minimum eighteen-cell steam radius");
            extent.Extend(first+new IntVec3(9,0,0));
            Check(Mathf.Abs(extent.Radius-30f)<.001f,"ten-cell collision produces thirty-cell steam range (3x)");
            var gradient=new ElementalSteamCloud{center=first,min=first,max=first,expires=1000};
            gradient.sources.Add(new ElementalSteamSource{cell=first,born=0,lastContact=300});
            Check(gradient.Density(first,300)>gradient.Density(first+new IntVec3(4,0,0),300)&&
                gradient.Density(first+new IntVec3(4,0,0),300)>gradient.Density(first+new IntVec3(8,0,0),300),"steam density decreases with distance from contact");
            Check(gradient.Density(first+new IntVec3(4,0,0),10)==0&&gradient.Density(first+new IntVec3(4,0,0),240)>0,
                "steam reaches outer cells gradually rather than appearing everywhere at once");
            Check(gradient.Density(first,120)>gradient.Density(first,0),"contact-point steam becomes denser gradually");
            var steam=map.GetComponent<MapComponent_ElementalSteam>();
            IntVec3 cell=GenRadial.RadialCellsAround(map.Center,25,true).First(c=>c.InBounds(map)&&c.DistanceTo(first)>12&&c.Standable(map)&&c.GetFirstPawn(map)==null&&c.GetFirstBuilding(map)==null);
            pressure.Touch(null,ChakraNature.Fire,cell,600,100);
            pressure.Touch(null,ChakraNature.Water,cell,600,200);
            Check(steam.Contains(cell),"water touching fire also creates steam");
            Pawn pawn=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(pawn,cell,map);
            try
            {
                float accuracy=pawn.GetStatValue(StatDefOf.ShootingAccuracyPawn);
                Find.TickManager.DebugSetTicksGame((Find.TickManager.TicksGame/30+1)*30);
                steam.MapComponentTick();
                float reduced=pawn.GetStatValue(StatDefOf.ShootingAccuracyPawn);
                Check(accuracy>0&&Mathf.Abs(reduced-accuracy*.1f)<.0001f,"steam reduces actual shooting accuracy by 90 percent");
                steam.MapComponentTick();
                Check(pawn.health.hediffSet.hediffs.Count(h=>h.def.defName=="NS_SteamObscured")==1,"repeated contact does not stack accuracy penalties");
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+1860);
                steam.MapComponentTick();
                Check(!steam.Contains(cell),"steam expires after collision stops");
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+30);
                steam.MapComponentTick();
                Check(!pawn.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("NS_SteamObscured")),"obscured status expires after leaving steam");
                Check(Mathf.Abs(pawn.GetStatValue(StatDefOf.ShootingAccuracyPawn)-accuracy)<.0001f,"shooting accuracy recovers after steam clears");
            }
            finally{pawn.Destroy(DestroyMode.Vanish);}
        }
        private void TestContinuousStream(MapComponent_ElementalPressure pressure,IntVec3 origin)
        {
            Pawn caster=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
            GenSpawn.Spawn(caster,origin,map);
            try
            {
                var type=typeof(MapComponent_NinjutsuEffects).GetNestedType("FireStream",System.Reflection.BindingFlags.NonPublic);
                object stream=Activator.CreateInstance(type,true);
                Action<string,object> set=(name,value)=>type.GetField(name).SetValue(stream,value);
                set("caster",caster);set("origin",origin);set("direction",Vector3.forward);set("maxDistance",20f);
                set("front",4f);set("speed",.38f);set("tail",11f);set("endHalfWidth",1f);set("pressure",100f);
                IntVec3 contact=origin+new IntVec3(0,0,3);
                pressure.Touch(null,ChakraNature.Water,contact,2000,10000);
                var tick=typeof(MapComponent_NinjutsuEffects).GetMethod("TickStream",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                tick.Invoke(map.GetComponent<MapComponent_NinjutsuEffects>(),new[]{stream});
                var contacts=(System.Collections.Generic.HashSet<IntVec3>)type.GetField("contacts").GetValue(stream);
                Check(contacts.Contains(contact),"fire stream detects water along its path before its target");
                var steam=map.GetComponent<MapComponent_ElementalSteam>();
                var clouds=(System.Collections.Generic.List<ElementalSteamCloud>)typeof(MapComponent_ElementalSteam).GetField("clouds",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(steam);
                int expiry=clouds.Max(c=>c.expires);
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame+120);
                tick.Invoke(map.GetComponent<MapComponent_NinjutsuEffects>(),new[]{stream});
                Check(clouds.Max(c=>c.expires)>expiry&&contacts.Contains(contact),"clipped continuous fire keeps colliding and generating steam");
                pressure.ReleaseWaterWall(contact,null,10000);
                tick.Invoke(map.GetComponent<MapComponent_NinjutsuEffects>(),new[]{stream});
                Check(!contacts.Contains(contact),"stream re-evaluates collision when water disappears");
            }
            finally{caster.Destroy(DestroyMode.Vanish);}
        }
    }
}
