#if RIMWORLD_1_7
using System;
using System.Collections.Generic;
using System.Diagnostics;
using NinjutsuSystem.Visuals215;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class MapComponent_NightGuyDragon : MapComponent
    {
        private const int MaxEffects=4;
        private readonly List<Effect> effects=new List<Effect>(MaxEffects);

        public MapComponent_NightGuyDragon(Map map) : base(map) { }

        internal bool Track(Pawn pawn,Vector3 direction,float distance,float charge,float dash)
        {
            var effect=FindActive(pawn);
            if(effect==null)
            {
                if(effects.Count>=MaxEffects)return false;
                effect=new Effect(pawn,direction,distance,Find.TickManager.TicksGame);
                effects.Add(effect);
            }
            effect.Track(pawn.DrawPos,charge,dash,Find.TickManager.TicksGame);
            return true;
        }

        internal bool Strike(Pawn pawn)
        {
            var effect=FindActive(pawn);
            if(effect==null)return false;
            effect.Track(pawn.DrawPos,1,1,Find.TickManager.TicksGame);
            effect.Finish(Find.TickManager.TicksGame,true);
            return true;
        }

        private Effect FindActive(Pawn pawn)
        {
            foreach(var effect in effects)
                if(effect.Pawn==pawn && !effect.Finished)return effect;
            return null;
        }

        public override void MapComponentTick()
        {
            if(effects.Count==0)return;
            int now=Find.TickManager.TicksGame;
            for(int i=effects.Count-1;i>=0;i--)
            {
                var effect=effects[i];
                if(effect.Tick(now,map))continue;
                effect.Dispose();
                effects.RemoveAt(i);
            }
        }

        public override void MapComponentUpdate()
        {
            if(effects.Count==0 || Find.CurrentMap!=map)return;
            foreach(var effect in effects)effect.Draw();
        }

        public override void MapRemoved()
        {
            foreach(var effect in effects)effect.Dispose();
            effects.Clear();
        }

        private sealed class Effect : IDisposable
        {
            private const float WebChargeSeconds=3.45f;
            private const int StepInterval=2, TailTicks=140;
            private readonly NightGuyDragonFlow steam;
            private readonly Vector3 origin,forward,side;
            // The same grid unit must cover the same map distance for every cast.
            internal const float CellsPerGridUnit=.5f;
            private readonly bool measure;
            private Vector3 position;
            private float charge,dash,clock;
            private int lastTrack,lastStep,lastUpload=-1,finishTick=-1,steps;
            private bool struck,reportedCharge;
            private double elapsedMs,peakMs;
            private Texture2D texture;
            private Material material;
            private Color32[] pixels;

            internal Pawn Pawn { get; private set; }
            internal bool Finished => finishTick>=0;

            internal Effect(Pawn pawn,Vector3 direction,float distance,int now)
            {
                Pawn=pawn;
                direction.y=0;
                forward=direction.sqrMagnitude>.001f ? direction.normalized : Vector3.forward;
                side=Vector3.Cross(Vector3.up,forward);
                origin=position=pawn.DrawPos;
                steam=new NightGuyDragonFlow(unchecked(pawn.thingIDNumber*7919+now),
                    Mathf.CeilToInt(Mathf.Max(0f,distance)/CellsPerGridUnit));
                lastTrack=now;
                lastStep=now-StepInterval;
                measure=NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-visual-test");
            }

            internal void Track(Vector3 pos,float chargeProgress,float dashProgress,int now)
            {
                position=pos;
                charge=Mathf.Clamp01(chargeProgress);
                dash=Mathf.Clamp01(dashProgress);
                lastTrack=now;
            }

            internal void Finish(int now,bool hit)
            {
                finishTick=now;
                struck=hit;
                Pawn=null;
            }

            internal bool Tick(int now,Map map)
            {
                if(!Finished && (Pawn?.Map!=map || Pawn.Dead || now-lastTrack>5))Finish(now,false);
                int tail=Finished ? now-finishTick : -1;
                if(tail>=TailTicks)return false;
                int ticks=now-lastStep;
                if(ticks<StepInterval)return true;
                lastStep=now;
                var delta=position-origin;
                var caster=new P2(NightGuyDragonFlow.SourceX+Vector3.Dot(delta,forward)/CellsPerGridUnit,
                    NightGuyDragonFlow.SourceY+Vector3.Dot(delta,side)/CellsPerGridUnit);
                float dt=ticks/60f;
                if(!Finished && charge<1f)dt*=WebChargeSeconds/3f;
                clock=Math.Max(clock+dt,charge*WebChargeSeconds);
                long start=measure ? Stopwatch.GetTimestamp() : 0L;
                steam.Step(clock,dt,caster,dash,tail<0 ? -1f : tail/60f,struck);
                if(measure)
                {
                    double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                    elapsedMs+=ms;
                    peakMs=Math.Max(peakMs,ms);
                    steps++;
                }
                return true;
            }

            internal void Draw()
            {
                if(lastUpload!=lastStep)
                {
                    Upload();
                    lastUpload=lastStep;
                }
                if(material==null)return;
                Vector3 center=origin+forward*((steam.Grid.w*.5f-NightGuyDragonFlow.SourceX)*CellsPerGridUnit)
                    +side*((steam.Grid.h*.5f-NightGuyDragonFlow.SourceY)*CellsPerGridUnit);
                center.y=AltitudeLayer.Pawn.AltitudeFor()-.005f;
                var size=new Vector3(steam.Grid.w*CellsPerGridUnit,1,steam.Grid.h*CellsPerGridUnit);
                Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(center,Quaternion.LookRotation(-side),size),material,0);
            }

            private void Upload()
            {
                int w=steam.Grid.w,h=steam.Grid.h;
                if(texture==null)
                {
                    texture=new Texture2D(w,h,TextureFormat.RGBA32,false)
                    {name="NightGuyDragonSteam",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    material=new Material(ShaderDatabase.Transparent){mainTexture=texture};
                    pixels=new Color32[w*h];
                }
                for(int y=0;y<h;y++)
                    for(int x=0;x<w;x++)
                        pixels[(h-1-y)*w+x]=steam.Shade(y*w+x);
                texture.SetPixels32(pixels);
                texture.Apply(false,false);
                if(measure && !reportedCharge && charge>=.77f && dash==0 && steps>0)
                {
                    int visible=0;
                    foreach(Color32 pixel in pixels)if(pixel.a>24)visible++;
                    reportedCharge=true;
                    Log.Message($"[NightGuyDragon] charge texture: {visible} visible pixels; alpha 95%, highlight 99%, tint 46% #EB1E1E; simulation {elapsedMs/steps:F2} ms mean, {peakMs:F2} ms peak.");
                }
            }

            public void Dispose()
            {
                if(material!=null)UnityEngine.Object.Destroy(material);
                if(texture!=null)UnityEngine.Object.Destroy(texture);
                if(measure && steps>0)
                    Log.Message($"[NightGuyDragon] {steps} simulation steps, {elapsedMs/steps:F2} ms mean, {peakMs:F2} ms peak.");
            }
        }
    }
}
#endif