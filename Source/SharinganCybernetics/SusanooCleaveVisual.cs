using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class MapComponent_SusanooCleave : MapComponent
    {
        private sealed class SwingState
        { internal Pawn pawn;internal int stage,start;internal Vector3 direction;internal SusanooPalette palette; }
        private readonly Dictionary<Pawn,SwingState> swings=new Dictionary<Pawn,SwingState>();
        private List<SusanooCleave.Strike> pending=new List<SusanooCleave.Strike>();
        private Mesh sword;
        private static readonly Material[] blades=new Material[SusanooPalette.Count],trails=new Material[SusanooPalette.Count];
        private readonly SusanooEnergyVisual energy=new SusanooEnergyVisual();
        internal void Energy(SusanooCleave.Strike strike)=>energy.Launch(strike);
        internal void Explosion(IntVec3 center,float radius,SusanooPalette palette)=>energy.Blast(center,radius,Find.TickManager.TicksGame,palette);
        internal const int SwingTicks=24;
        public MapComponent_SusanooCleave(Map map):base(map){}
        // The PNG points along +X, with its bright cutting edge on local -Z.
        // Sweep toward that edge: increasing the old angle led with the blunt +Z spine.
        internal static float SwingAngle(float progress)=>Mathf.Lerp(62f,-62f,Mathf.SmoothStep(0,1,Mathf.Clamp01(progress)));
        internal static Quaternion BladeRotation(Vector3 direction,float progress)
        {
            float heading=Mathf.Atan2(direction.z,direction.x)*Mathf.Rad2Deg;
            return Quaternion.AngleAxis(-heading-SwingAngle(progress),Vector3.up);
        }
        internal static Mesh BuildSwordMesh()
        {
            var mesh=new Mesh();
            // Exact 2172 x 724 PNG: grip center u=.13, v=.50; no UV flip or resampling.
            mesh.vertices=new[]{new Vector3(-.13f,0,-.5f/3),new Vector3(-.13f,0,.5f/3),
                new Vector3(.87f,0,.5f/3),new Vector3(.87f,0,-.5f/3)};
            mesh.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateBounds();return mesh;
        }
        internal static bool Alive(int now,int start)=>now>=start&&now-start<SwingTicks;
        internal void Swing(Pawn pawn,int stage,Vector3 direction)
        {swings[pawn]=new SwingState{pawn=pawn,stage=stage,start=Find.TickManager.TicksGame,direction=direction,palette=SusanooPalette.ForPawn(pawn)};}
        internal void Queue(SusanooCleave.Strike strike)=>pending.Add(strike);
        public override void MapComponentTick()
        {
            if(pending.Count==0)return;
            int now=Find.TickManager.TicksGame;
            for(int i=pending.Count-1;i>=0;i--)
            {
                var strike=pending[i];
                if(strike==null||strike.dueTick>now+600)
                {pending.RemoveAt(i);continue;}
                if(strike.dueTick>now)continue;
                // Remove first: a destroyed target or an interrupted cast cannot replay the same impact.
                pending.RemoveAt(i);SusanooCleave.Resolve(strike);
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref pending,"susanooPendingCleaves",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                pending=pending??new List<SusanooCleave.Strike>();
                pending.RemoveAll(s=>s?.caster==null||s.form<0||s.form>5||s.step<0||s.step>SusanooCleave.WaveSteps||s.blastStep<0||s.blastStep>SusanooCleave.BlastLayers(s.form)||
                    float.IsNaN(s.damageScale)||float.IsInfinity(s.damageScale)||s.damageScale<0);
                foreach(var strike in pending)
                {
                    strike.map=map;
                    if(!strike.impact.IsValid)strike.impact=strike.primary?.Position??strike.origin;
                    strike.struck=strike.struck??new List<Thing>();
                    strike.struck.RemoveAll(t=>t==null);
                    strike.packets=strike.packets??new List<SusanooDeferredMelee.Packet>();strike.packets.RemoveAll(p=>p==null);
                    strike.blasted=strike.blasted??new List<Thing>();strike.blasted.RemoveAll(t=>t==null);
                    strike.ashCells=strike.ashCells??new List<IntVec3>();
                    if(strike.ashCells.Count>SusanooCleave.AshCellCap)strike.ashCells=strike.ashCells.Take(SusanooCleave.AshCellCap).ToList();
                    if(strike.form==5&&strike.hit)energy.Restore(strike);
                }
            }
        }
        internal static Material SwordMaterial(SusanooPalette palette,bool isTrail)
        {
            const string path="Things/Pawn/Susanoo/SusanooSwingSword";
            if(!isTrail)return blades[palette.Index]??=palette.Art(path);
            Color tint=palette.IsPurple?new Color(.80f,.56f,1,.16f):SusanooPalette.WithAlpha(palette.Tint,.16f);
            var blade=SwordMaterial(palette,false);
            return trails[palette.Index]??=MaterialPool.MatFrom((Texture2D)blade.mainTexture,ShaderDatabase.Transparent,tint);
        }
        public override void MapComponentDraw()
        {
            if(Find.CurrentMap!=map)return;
            energy.Draw(map);
            if(swings.Count==0)return;
            int now=Find.TickManager.TicksGame;
            foreach(Pawn pawn in swings.Keys.ToList())
            {
                SwingState s=swings[pawn];
                if(!Alive(now,s.start)||pawn?.Spawned!=true||pawn.Map!=map||pawn.Dead||pawn.Downed||
                    SusanooCleave.Form(pawn)!=s.stage)
                {swings.Remove(pawn);continue;}
                if(map.fogGrid?.IsFogged(pawn.Position)==true)continue;
                sword??=BuildSwordMesh();
                Material blade=SwordMaterial(s.palette,false),trail=SwordMaterial(s.palette,true);
                float progress=(now-s.start)/(float)SwingTicks;
                Vector3 anchor=pawn.DrawPos+(MajesticSusanoo.Active(pawn)?MajesticSusanoo.Hand(pawn):SusanooArtLayout.Hand(s.stage,pawn.Rotation));
                anchor.y=AltitudeLayer.MoteOverhead.AltitudeFor()+(pawn.Rotation==Rot4.North?.001f:.022f);
                float length=SusanooCleave.Ranges[s.stage]/.87f;
                // Two faint trailing poses and one blade, only during this short attack event.
                for(int i=2;i>=0;i--)
                {
                    float pose=Mathf.Max(0,progress-i*.065f);
                    Quaternion rotation=BladeRotation(s.direction,pose);
                    Graphics.DrawMesh(sword,Matrix4x4.TRS(anchor,rotation,new Vector3(length,1,length)),i==0?blade:trail,0);
                }
            }
        }
        public override void MapRemoved(){energy.Dispose();swings.Clear();pending.Clear();if(sword!=null)Object.Destroy(sword);sword=null;}
    }
}
