using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class MokutonCosts
    {
        public static float Quote(Pawn pawn,string id,float? fraction=null,int count=1)
        {
            var art=Mokuton.Art(id);var pool=ChakraUtility.Comp(pawn);
            if(art==null||pool==null||count<1)return float.NaN;
            float result=pool.Maximum*(fraction??art.costFraction)*art.At(art.costLevels,Mokuton.Level(pawn,id))*count*Mokuton.Config.cost*NinjutsuBalance.S.chakraCost;
            return Finite(result)&&result>=0f?result:float.NaN;
        }
        public static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        public static bool Ready(Pawn pawn,string id,out string reason,float? fraction=null,int count=1,bool validateEffect=true)
        {
            if(pawn?.Spawned!=true||pawn.Dead||pawn.Downed){reason="MW_CasterUnavailable".Translate();return false;}
            if(!Mokuton.Eligible(pawn,out reason)||!ChakraAffinityUtility.Allowed(pawn,id,out reason))return false;
            var art=Mokuton.Art(id);
            if(art==null){reason="MW_UnknownArt".Translate();return false;}
            if(art.optionalLifeArt&&!Mokuton.Config.lifeArts){reason="MW_LifeDisabled".Translate();return false;}
            if(art.requiresSage&&!SageModeUtility.Active(pawn)){reason="MW_RequireSage".Translate();return false;}
            if(validateEffect&&!WoodAdvanced.Ready(pawn,art,out reason))return false;
            var pool=ChakraUtility.Comp(pawn);float cost=Quote(pawn,id,fraction,count);
            if(pool==null||ChakraUtility.IsFullySealed(pawn)||!Finite(cost)||pool.chakra+.0001f<cost)
            {reason="MW_CostUnavailable".Translate(Finite(cost)?cost:0f,pool?.chakra??0f);return false;}
            reason=null;return true;
        }
        // No reservation modifies the reservoir. A single game-thread commit
        // validates twice and pays only after the entire effect was constructed.
        public static bool Commit(Pawn pawn,string id,Func<bool> create,Action rollback,out string reason,float? fraction=null,int count=1)
        {
            if(!Ready(pawn,id,out reason,fraction,count))return false;
            var pool=ChakraUtility.Comp(pawn);float before=pool.chakra;
            try
            {
                if(!create()){rollback?.Invoke();reason="MW_InvalidPlacement".Translate();return false;}
                if(!Ready(pawn,id,out reason,fraction,count,false)){rollback?.Invoke();return false;}
                float cost=Quote(pawn,id,fraction,count);
                if(pool.chakra+.0001f<cost){rollback?.Invoke();reason="MW_CostUnavailable".Translate(cost,pool.chakra);return false;}
                pool.Spend(cost);
                pool.RecordUse(id);
                SageModeUtility.SpendNaturalEnergyForNinjutsu(pawn,cost);
                return true;
            }
            catch(Exception error)
            {
                rollback?.Invoke();pool.chakra=before;
                Log.Warning("[Mokuton] Rolled back "+id+": "+error.Message);reason="MW_CreationFailed".Translate();return false;
            }
        }
    }
}
