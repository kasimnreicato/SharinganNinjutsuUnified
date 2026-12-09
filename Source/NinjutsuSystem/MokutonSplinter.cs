using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Projectile_WoodSplinter : Bullet
    {
        public string artId="NS_WoodCutting";public int skill=1;
        protected override void DrawAt(Vector3 drawLoc,bool flip=false) { }
        internal void DrawWood(WoodMeshFrame mesh,int tick)
        {
            Vector3 tip=DrawPos;tip.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.04f;
            Vector3 axis=ExactRotation*Vector3.forward;axis.y=0;axis.Normalize();
            Vector3 back=tip-axis*1.14f;
            mesh.Timber(back,tip,.11f,.006f,1f,.93f);
            mesh.Line(back-axis*.47f,tip,.056f,.008f,WoodMeshFrame.Alpha(WoodMeshFrame.Sap,0),WoodMeshFrame.Alpha(WoodMeshFrame.Sap,.82f));
            Vector3 side=new Vector3(axis.z,0,-axis.x);
            for(int i=0;i<4;i++)
            {
                float along=((tick+i*4)%18)/18f;
                Vector3 root=back-axis*along*1.15f+side*Mathf.Sin(i*3.1f)*along*.29f;
                mesh.Leaf(root,root-axis*.15f,.05f,WoodMeshFrame.Alpha(WoodMeshFrame.Cut,1f-along));
            }
        }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            var caster=Launcher as Pawn;Map map=Map;IntVec3 cell=Position;
            if(!blockedByShield&&hitThing!=null)
            {
                var art=Mokuton.Art(artId);var damage=WoodCombat.Hit(caster,hitThing,art,skill,art.damage);
                if(damage.totalDamageDealt>0f&&hitThing is Pawn pawn&&!pawn.Dead)
                {
                    var def=DefDatabase<HediffDef>.GetNamed("NS_MokutonSplinter");var h=pawn.health.hediffSet.GetFirstHediffOfDef(def);bool fresh=h==null;
                    if(fresh)h=HediffMaker.MakeHediff(def,pawn);
                    h.TryGetComp<HediffComp_WoodSplinter>().Initialize(caster,art,skill);
                    if(fresh)pawn.health.AddHediff(h);
                }
            }
            WoodVisuals.At(map,blockedByShield?WoodMotion.Break:WoodMotion.Weave,cell,.93f);
            Destroy(DestroyMode.Vanish);
        }
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref artId,"woodArt","NS_WoodCutting");Scribe_Values.Look(ref skill,"woodLevel",1);}
    }
    public sealed class CompProperties_WoodSplinter : HediffCompProperties
    {public CompProperties_WoodSplinter(){compClass=typeof(HediffComp_WoodSplinter);}}
    public sealed class HediffComp_WoodSplinter : HediffComp
    {
        private Pawn caster;private int level=1,expires,next,hits;private float drained,budget;
        public void Initialize(Pawn owner,WoodArtDef art,int skill)
        {caster=owner;level=skill;expires=Find.TickManager.TicksGame+Mathf.RoundToInt(art.duration*art.At(art.durationLevels,level));next=Find.TickManager.TicksGame+Mathf.Max(15,Mathf.RoundToInt(art.dotInterval*art.At(art.chargeLevels,level)));hits=0;drained=0;budget=(ChakraUtility.Comp(parent.pawn)?.Maximum??0)*art.maxDrainFraction;}
        public override bool CompShouldRemove=>caster==null||caster.Dead||parent.pawn.Dead||Find.TickManager.TicksGame>=expires||hits>=(Mokuton.Art("NS_WoodCutting")?.maxDotHits??8);
        public override void CompPostTick(ref float severityAdjustment)
        {
            int now=Find.TickManager.TicksGame;if(now<next||CompShouldRemove)return;var art=Mokuton.Art("NS_WoodCutting");next=now+Mathf.Max(15,Mathf.RoundToInt(art.dotInterval*art.At(art.chargeLevels,level)));hits++;
            WoodCombat.Hit(caster,parent.pawn,art,level,art.dotDamage);
            if(parent.pawn.Spawned)WoodVisuals.At(parent.pawn.Map,WoodMotion.Weave,parent.pawn.Position,.69f);
            float amount=Mathf.Min(Mathf.Max(0,budget-drained),(ChakraUtility.Comp(parent.pawn)?.Maximum??0)*art.drainFraction*art.At(art.powerLevels,level));if(amount>0)drained+=ChakraUtility.SpendChakra(parent.pawn,amount);
        }
        public override void CompExposeData()
        {base.CompExposeData();Scribe_References.Look(ref caster,"woodCaster");Scribe_Values.Look(ref level,"woodLevel",1);Scribe_Values.Look(ref expires,"woodExpires");Scribe_Values.Look(ref next,"woodNext");Scribe_Values.Look(ref hits,"woodHits");Scribe_Values.Look(ref drained,"woodDrained");Scribe_Values.Look(ref budget,"woodBudget");}
    }
}
