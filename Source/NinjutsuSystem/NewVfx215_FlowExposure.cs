using System;
using System.Collections.Generic;

namespace NinjutsuSystem.Visuals215
{
    // One definition of visible flame is shared by drawing and contact.
    public static class FlowExposure
    {
        public static float Alpha(float fuel,float heat,float fade=1,float border=1)
        {return fuel<.018f||heat<.025f?0:Math.Max(0,Math.Min(1,(fuel-.018f)*5.8f))*.97f*fade*border;}
        public static float Contact(float fuel,float heat,float alpha)
        {return alpha<.38f||heat<.16f?0:Math.Min(1,Math.Max(0,fuel*heat*2));}
    }
    public sealed class FlowHeatDose
    {
        readonly Dictionary<int,float> doses=new Dictionary<int,float>();
        readonly HashSet<int> attempted=new HashSet<int>();
        public bool Add(int cell,float heat,float dt,float threshold=.18f)
        {
            if(heat<=0||attempted.Contains(cell))return false;
            doses.TryGetValue(cell,out float old);float value=old+heat*dt;doses[cell]=value;
            if(value<threshold)return false;attempted.Add(cell);return true;
        }
    }
}
