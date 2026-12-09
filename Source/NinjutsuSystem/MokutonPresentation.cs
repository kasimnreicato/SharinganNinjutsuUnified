using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class WoodCombatPresentation
    {
        internal static void Palms(CompWoodConstruct source)
        {
            Map map=source.parent.Map;
            Vector3 target=source.aimCell.ToVector3Shifted();
            float statueScale=WoodMotionModels.BuddhaScale(source);
            Vector3 origin=BuddhaMarch.DrawPosition(source,Find.TickManager.TicksGame)+new Vector3(0,0,statueScale*1.25f);
            int count=3+Mokuton.Config.visualQuality*2;
            int seed=Find.TickManager.TicksGame+source.parent.thingIDNumber;
            for(int i=0;i<count;i++)
            {
                var offset=WoodMeshFrame.Dir(i*2.39996f+seed*.18f)*Mathf.Min(6.5f,source.radius)*(.14f+.56f*WoodMeshFrame.Noise(seed,i));
                var start=origin+new Vector3((i-(count-1)*.5f)*statueScale*.32f,0,.34f*statueScale*WoodMeshFrame.Noise(seed,i+7));
                WoodVisuals.Emit(map,WoodMotion.Palm,start,target+offset,2.3f+source.level*.23f,i*2);
            }
        }
    }
}
