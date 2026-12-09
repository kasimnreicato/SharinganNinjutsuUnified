namespace NinjutsuSystem.Visuals215
{
    // Visual quality must never choose solver dimensions or contact rules.
    public static class VisualQuality
    {
        public const int FireWidth=112,FireHeight=112,WaterWidth=160,WaterHeight=96;
        public static string Name(VfxQuality q)=>q==VfxQuality.Low?"流畅":q==VfxQuality.High?"极致":"普通";
        public static int MeshStride(VfxQuality q)=>q==VfxQuality.Low?2:1;
        public static int MeshInterval(VfxQuality q)=>q==VfxQuality.Low?6:3;
        public static int FireStreaks(VfxQuality q)=>q==VfxQuality.Low?0:q==VfxQuality.High?96:32;
        public static int WaterTrails(VfxQuality q)=>q==VfxQuality.Low?0:q==VfxQuality.High?320:100;
        public static int WaterDrops(VfxQuality q)=>q==VfxQuality.Low?24:q==VfxQuality.High?260:100;
        public static int WaterCrests(VfxQuality q)=>q==VfxQuality.Low?8:q==VfxQuality.High?128:48;
        public static int SteamPuffs(VfxQuality q)=>q==VfxQuality.Low?24:q==VfxQuality.High?160:72;
        public static int SteamSegments(VfxQuality q)=>q==VfxQuality.Low?8:q==VfxQuality.High?16:12;
        public static int SteamLobes(VfxQuality q)=>q==VfxQuality.Low?1:q==VfxQuality.High?3:2;
    }
}
