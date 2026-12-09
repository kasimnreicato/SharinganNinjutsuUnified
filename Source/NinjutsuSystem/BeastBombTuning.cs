using UnityEngine;
namespace NinjutsuSystem
{
    public static class BeastBombTuning
    {
        public const float Range=120f, Speed=90f;
        public const float DamageMultiplier=3f;
        public const float SelfBuffer=20f, MinimumRange=30f;
        public static float MinimumDistance(float blastRadius)=>Mathf.Max(MinimumRange,blastRadius+SelfBuffer);
        public const int Bubbles=30, BubbleTicks=72;
        public static int ChargeTicks(int original,bool manifested,bool followup=false)=>followup?(manifested?20:60):manifested?Mathf.Max(60,original/6):original;
        public static float Diameter(float single,bool volley)=>single*(volley?.7f:1f);
        public static float VolleyFactor=>1f/3f;
        public static int Shots(int tails,int requested)=>Mathf.Clamp(requested,1,tails>=8?3:1);
        public static int[] FireModes(int tails)=>tails==9?new[]{1,3}:new[]{tails>=8?3:1};
        public static float BubbleProgress(int index,int tick)
        {
            bool red=RedBubble(index);
            int slot=red?index/5:index-index/5-1,count=red?Bubbles/5:Bubbles-Bubbles/5;
            return Mathf.Repeat(tick/(float)BubbleTicks+slot/(float)count,1f);
        }
        public static bool RedBubble(int index)=>index%5==0;
        public static Vector3 BubbleOffset(int index,float progress,float diameter)
        {
            float angle=index*2.399963f+progress*.55f;
            float radius=(diameter*.6f+2.8f+(index%4)*.65f)*(1f-Mathf.SmoothStep(0,1,progress));
            return new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius*.82f);
        }
        public static float BubbleSize(int index,float progress,float diameter)=>
            Mathf.Max(.4f,diameter*(.085f+(index%4)*.018f))*Mathf.Clamp01(progress/.12f)*Mathf.Clamp01((1-progress)/.14f);
    }
}
