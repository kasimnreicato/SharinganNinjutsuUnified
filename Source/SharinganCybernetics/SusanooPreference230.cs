using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using UnityEngine;
using Verse;
namespace SharinganCybernetics
{
    /// <summary>形态选择属于角色而非短时须佐Hediff，因此关闭、破盾、离图与读档后仍保留。</summary>
    public sealed class GameComponent_SusanooPreference230:GameComponent
    {
        Dictionary<Pawn,int> preferred=new Dictionary<Pawn,int>();List<Pawn> keys;List<int> values;
        public GameComponent_SusanooPreference230(Game game){}
        public static GameComponent_SusanooPreference230 Current=>NinjaMapComponents225.Get<GameComponent_SusanooPreference230>(Verse.Current.Game);
        public int Get(Pawn pawn,int unlocked)=>Mathf.Clamp(pawn!=null&&preferred.TryGetValue(pawn,out int stage)?stage:unlocked,0,unlocked);
        public void Select(Pawn pawn,int stage){if(pawn!=null)preferred[pawn]=Mathf.Clamp(stage,0,SusanooGrowthUtility.Stage(pawn));}
        public override void ExposeData()
        {
            base.ExposeData();Scribe_Collections.Look(ref preferred,"susanooPreferredForms230",LookMode.Reference,LookMode.Value,ref keys,ref values);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){preferred??=new Dictionary<Pawn,int>();preferred=preferred.Where(x=>x.Key!=null&&!x.Key.Destroyed).ToDictionary(x=>x.Key,x=>Mathf.Clamp(x.Value,0,5));}
        }
    }
}
