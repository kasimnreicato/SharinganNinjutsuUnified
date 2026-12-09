using System;using System.Collections.Concurrent;using System.Collections.Generic;using System.Linq;using System.Reflection;using HarmonyLib;using RimWorld;using UnityEngine;using Verse;
namespace SharinganCybernetics {
 [StaticConstructorOnStartup]
 public static class AnimatedOcular180 {
  static readonly ConcurrentDictionary<string,Graphic> graphics=new ConcurrentDictionary<string,Graphic>();
  static readonly ConcurrentDictionary<string,Material> materials=new ConcurrentDictionary<string,Material>();
  static readonly ConcurrentQueue<Action> pending=new ConcurrentQueue<Action>();
  static readonly ConcurrentDictionary<string,byte> queued=new ConcurrentDictionary<string,byte>();
  public static int Pending=>queued.Count;
  public static void Pump(){for(int i=0;i<16&&pending.TryDequeue(out var work);i++)work();}
  static readonly Dictionary<Texture2D,Color32[]> pixels=new Dictionary<Texture2D,Color32[]>();
  static readonly HashSet<Texture2D> unreadable=new HashSet<Texture2D>();
  static readonly Dictionary<string,string> eyeNames=new Dictionary<string,string>{{"SC_SingleTomoeHediff","SingleTomoe"},{"SC_DoubleTomoeHediff","DoubleTomoe"},{"SC_TripleTomoeHediff","TripleTomoe"},{"SC_MangekyoHediff","Mangekyo"},{"SC_EternalMangekyoHediff","EternalMangekyo"},{"SC_RinneganHediff","Rinnegan"}};
  static FieldInfo nodeController,nodeLayer,faSettings,swapEyes;
  public static bool Patched {get;private set;}
  static AnimatedOcular180(){
   var type=AccessTools.TypeByName("FacialAnimation.EyeballControllerComp");
   var method=type==null?null:AccessTools.Method(type.BaseType,"GetGraphic");
   var harmony=new Harmony("Codex.SharinganCybernetics.AnimatedEyes180");
   if(method!=null){harmony.Patch(method,postfix:new HarmonyMethod(typeof(AnimatedOcular180),nameof(AfterGraphic)));Patched=true;}
   var nodeType=AccessTools.TypeByName("FacialAnimation.NLFacialAnimationPartNode");
   if(nodeType!=null){nodeController=AccessTools.Field(nodeType,"controller");nodeLayer=AccessTools.Field(nodeType,"layerType");harmony.Patch(AccessTools.Method(nodeType,"GraphicFor"),postfix:new HarmonyMethod(typeof(AnimatedOcular180),nameof(AfterNode)));Patched=true;}
   var modType=AccessTools.TypeByName("FacialAnimation.FacialAnimationMod");faSettings=modType==null?null:AccessTools.Field(modType,"Settings");
   if(faSettings!=null)swapEyes=AccessTools.Field(faSettings.FieldType,"SwitchLeftAndRightEyes");
  }
  public static bool HasAnimation(Pawn pawn)=>Patched&&pawn?.AllComps?.Any(c=>c.GetType().FullName=="FacialAnimation.EyeballControllerComp")==true;
  public static string EyeTexture(Pawn pawn,bool left){
   var parts=pawn?.RaceProps?.body?.AllParts.Where(p=>SharinganUtility.IsSightPart(p)).ToList();if(parts==null)return null;
   var part=parts.FirstOrDefault(p=>(p.woundAnchorTag??p.untranslatedCustomLabel??p.Label).IndexOf(left?"Left":"Right",StringComparison.OrdinalIgnoreCase)>=0);
   if(part==null)return null;

   var eye=pawn.health.hediffSet.hediffs.FirstOrDefault(x=>x.Part==part&&eyeNames.ContainsKey(x.def.defName));
   return eye==null?null:"Things/Pawn/EyeOverlays/"+eyeNames[eye.def.defName];
  }
  static void AfterGraphic(object __instance,object __0,ref Graphic __result)=>__result=Adapt(__instance as ThingComp,__0.ToString(),__result);
  static void AfterNode(object __instance,ref Graphic __result)=>__result=Adapt(nodeController?.GetValue(__instance) as ThingComp,nodeLayer?.GetValue(__instance)?.ToString(),__result);
  public static Graphic Adapt(ThingComp comp,string layer,Graphic source){
   if(source==null||source is Graphic_AnimatedOcular180||SharinganModEntry.Settings?.drawHumanEyeOverlays==false)return source;
   var pawn=comp?.parent as Pawn;if(pawn==null||comp.GetType().FullName!="FacialAnimation.EyeballControllerComp")return source;
   if(layer!="Basic"&&layer!="L_Basic"&&layer!="R_Basic"&&layer!="Cover"&&layer!="L_Option"&&layer!="R_Option")return source;
   string left=EyeTexture(pawn,true),right=EyeTexture(pawn,false);if(left==null&&right==null)return source;
   var settings=faSettings?.GetValue(null);if(settings!=null&&swapEyes?.GetValue(settings) is bool swapped&&swapped){string old=left;left=right;right=old;}
   string key=source.GetHashCode()+"|"+layer+"|"+left+"|"+right;
   if(!graphics.TryGetValue(key,out var replacement)){replacement=new Graphic_AnimatedOcular180(source,left,right,layer);graphics[key]=replacement;}
   return replacement;
  }
  static Color32[] Read(Texture2D texture){
   if(texture==null||unreadable.Contains(texture))return null;
   if(pixels.TryGetValue(texture,out var p))return p;
   try{p=texture.GetPixels32();pixels[texture]=p;return p;}catch{unreadable.Add(texture);return null;}
  }
  public static Material MaterialFor(Material original,Rot4 facing,string left,string right,string layer){
   if(original==null||facing==Rot4.North)return original;
   string key=System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(original)+"|"+facing.AsInt+"|"+left+"|"+right+"|"+layer;
   if(materials.TryGetValue(key,out var old))return old;
   if(!UnityData.IsInMainThread){
    if(queued.TryAdd(key,0))pending.Enqueue(()=>{try{MaterialFor(original,facing,left,right,layer);}finally{queued.TryRemove(key,out _);}});
    return original;
   }
   var source=original.mainTexture as Texture2D;var src=Read(source);if(src==null)return original;
   var mask=original.HasProperty("_MaskTex")?original.GetTexture("_MaskTex") as Texture2D:null;var mp=Read(mask);
   var output=(Color32[])src.Clone();int w=source.width,h=source.height;bool changed=false;
   bool highlight=layer=="Cover"||layer.EndsWith("_Option");
   foreach(var bounds in Components(src,w,h,highlight?1:8)){
    int cx=(bounds.xMin+bounds.xMax)/2,cy=(bounds.yMin+bounds.yMax)/2;bool isLeft;
    if(layer.StartsWith("L_"))isLeft=true;else if(layer.StartsWith("R_"))isLeft=false;
    else if(facing==Rot4.East)isLeft=false;else if(facing==Rot4.West)isLeft=true;
    else if(mp!=null&&mask.width==w&&mask.height==h&&Math.Abs(mp[cy*w+cx].r-mp[cy*w+cx].g)>30)isLeft=mp[cy*w+cx].g>mp[cy*w+cx].r;
    else isLeft=cx>w/2;
    string path=isLeft?left:right;if(path==null)continue;
    if(highlight){for(int y=bounds.yMin;y<bounds.yMax;y++)for(int x=bounds.xMin;x<bounds.xMax;x++){int at=y*w+x;output[at]=new Color32(output[at].r,output[at].g,output[at].b,0);}changed=true;continue;}
    var eye=ContentFinder<Texture2D>.Get(path,false);var ep=Read(eye);if(ep==null)continue;
    int minx=eye.width,miny=eye.height,maxx=0,maxy=0;
    for(int y=0;y<eye.height;y++)for(int x=0;x<eye.width;x++)if(ep[y*eye.width+x].a>40){minx=Math.Min(x,minx);miny=Math.Min(y,miny);maxx=Math.Max(x,maxx);maxy=Math.Max(y,maxy);}
    if(maxx<=minx||maxy<=miny)continue;
    // The source artwork is a complete round eye. Use only its interior pattern;
    // tint the native iris silhouette instead of stamping its circular rim onto it.
    float span=path.EndsWith("Rinnegan")?.78f:.76f;
    for(int y=bounds.yMin;y<bounds.yMax;y++)for(int x=bounds.xMin;x<bounds.xMax;x++){
     float u=((x+.5f-bounds.xMin)/bounds.width-.5f)*span+.5f,v=((y+.5f-bounds.yMin)/bounds.height-.5f)*span+.5f;
     if(src[y*w+x].a<40)continue;
     int ex=Math.Min(maxx,minx+(int)(u*(maxx-minx))),ey=Math.Min(maxy,miny+(int)(v*(maxy-miny)));var sample=ep[ey*eye.width+ex];if(sample.a<40)continue;
     int at=y*w+x;
     // Native luminance retains the race's iris shading and dark lower edge.
     float shade=Mathf.Lerp(.20f,1f,Mathf.Max(src[at].r,Mathf.Max(src[at].g,src[at].b))/255f);
     Color col;
     if(path.EndsWith("Rinnegan"))col=new Color(sample.r/255f*.78f,sample.g/255f*.78f,sample.b/255f*.86f,1f)*shade;
     else{
      float ink=1f-Mathf.Clamp01(sample.r/180f);
      col=Color.Lerp(new Color(.80f,.065f,.085f),new Color(.035f,.022f,.025f),ink*.94f)*shade;
     }
     col.a=src[at].a/255f;output[at]=col;
     changed=true;
    }
   }
   if(!changed){materials[key]=original;return original;}
   var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){name="SC_AnimatedIris180",filterMode=source.filterMode,wrapMode=TextureWrapMode.Clamp};tex.SetPixels32(output);tex.Apply();
   var mat=new Material(original){name=original.name+"_SC_Iris180",mainTexture=tex};
   if(!highlight){
    if(layer.StartsWith("L_")||layer.StartsWith("R_"))mat.color=Color.white;
    else{if(right!=null)mat.color=Color.white;if(left!=null&&mat.HasProperty("_ColorTwo"))mat.SetColor("_ColorTwo",Color.white);}
   }
   materials[key]=mat;return mat;
  }
  // Find the actual pupil islands in this face style, rather than guessing race coordinates.
  public static List<RectInt> Components(Color32[] p,int w,int h,int minimum=8){
   var result=new List<RectInt>();var visited=new bool[p.Length];var queue=new Queue<int>();
   for(int start=0;start<p.Length;start++){
    if(visited[start]||p[start].a<40)continue;queue.Enqueue(start);visited[start]=true;int minx=w,miny=h,maxx=0,maxy=0,count=0;
    while(queue.Count>0){int at=queue.Dequeue(),x=at%w,y=at/w;count++;minx=Math.Min(minx,x);maxx=Math.Max(maxx,x);miny=Math.Min(miny,y);maxy=Math.Max(maxy,y);
     foreach(int next in new[]{x>0?at-1:-1,x+1<w?at+1:-1,y>0?at-w:-1,y+1<h?at+w:-1})if(next>=0&&!visited[next]&&p[next].a>=40){visited[next]=true;queue.Enqueue(next);}
    }
    if(count>=minimum&&count<w*h/8&&(minimum==1||maxx-minx>=3&&maxy-miny>=3))result.Add(new RectInt(minx,miny,maxx-minx+1,maxy-miny+1));
   }
   return result;
  }
 }
 public sealed class Graphic_AnimatedOcular180:Graphic {
  readonly Graphic source;readonly string left,right,layer;
  public Graphic_AnimatedOcular180(Graphic source,string left,string right,string layer){this.source=source;this.left=left;this.right=right;this.layer=layer;drawSize=source.drawSize;data=source.data;}
  public override Material MatAt(Rot4 rot,Thing thing=null)=>AnimatedOcular180.MaterialFor(source.MatAt(rot,thing),rot,left,right,layer);
  public override Material MatSingle=>MatAt(Rot4.South);
  public override bool ShouldDrawRotated=>source.ShouldDrawRotated;
 }
 public sealed class GameComponent_AnimatedOcular180:GameComponent {
  public GameComponent_AnimatedOcular180(Game game){}
  public override void GameComponentUpdate()=>AnimatedOcular180.Pump();
 }

}
