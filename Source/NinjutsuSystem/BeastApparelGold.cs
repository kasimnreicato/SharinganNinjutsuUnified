using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class BeastApparelPalette
    {
        public static Color32 Pixel(Color32 original,float glow)
        {
            if(original.a==0||glow<=0)return original;
            float peak=Mathf.Max(original.r,Mathf.Max(original.g,original.b))/255f;
            float light=(original.r*.2126f+original.g*.7152f+original.b*.0722f)/255f;
            float value=peak*.65f+light*.35f;
            // Keep black ink and folds, recolor even colors baked into the texture.
            Color gold=value<.14f?new Color(value*.9f,value*.65f,value*.22f):
                value<.67f?Color.Lerp(new Color(.34f,.12f,.005f),new Color(1,.72f,.035f),(value-.14f)/.53f):
                Color.Lerp(new Color(1,.72f,.035f),new Color(1,.98f,.57f),(value-.67f)/.33f);
            gold.a=original.a/255f;Color32 result=Color.Lerp(original,gold,Mathf.Clamp01(glow));result.a=original.a;return result;
        }
    }
    internal static class BeastApparelGold
    {
        private sealed class Entry { internal Texture source;internal Texture2D gold;internal int step,used;internal long bytes; }
        private static readonly List<Entry> cache=new List<Entry>();
        private static readonly HashSet<int> failed=new HashSet<int>();
        private static System.WeakReference<Game> game;
        private static readonly int mainTex=Shader.PropertyToID("_MainTex"),colorTwo=Shader.PropertyToID("_ColorTwo");
        private const long Budget=64*1024*1024;
        internal static bool IsApparel(PawnRenderNode node)
        {for(int i=0;node!=null&&i<32;i++,node=node.parent)if(node.apparel!=null)return true;return false;}
        private static Texture2D TextureFor(Texture original,int step)
        {
            if(game==null||!game.TryGetTarget(out Game previous)||previous!=Current.Game)
            {foreach(var e in cache)UnityEngine.Object.Destroy(e.gold);cache.Clear();failed.Clear();game=new System.WeakReference<Game>(Current.Game);}
            var found=cache.FirstOrDefault(e=>e.source==original&&e.step==step);
            if(found!=null){found.used=Time.frameCount;return found.gold;}
            if(original==null||failed.Contains(original.GetInstanceID()))return null;
            long bytes=(long)original.width*original.height*4;
            if(bytes>Budget/2)return null;
            while(cache.Count>=96||cache.Sum(e=>e.bytes)+bytes>Budget)
            {var oldest=cache.OrderBy(e=>e.used).FirstOrDefault();if(oldest==null)break;cache.Remove(oldest);UnityEngine.Object.Destroy(oldest.gold);}
            var active=RenderTexture.active;RenderTexture temporary=null;Texture2D readable=null,result=null;
            try
            {
                readable=original as Texture2D;
                if(readable==null||!readable.isReadable)
                {
                    temporary=RenderTexture.GetTemporary(original.width,original.height,0,RenderTextureFormat.ARGB32);
                    Graphics.Blit(original,temporary);RenderTexture.active=temporary;
                    readable=new Texture2D(original.width,original.height,TextureFormat.RGBA32,false);
                    readable.ReadPixels(new Rect(0,0,original.width,original.height),0,0,false);
                }
                var pixels=readable.GetPixels32();for(int i=0;i<pixels.Length;i++)pixels[i]=BeastApparelPalette.Pixel(pixels[i],step/16f);
                result=new Texture2D(original.width,original.height,TextureFormat.RGBA32,false){name="BeastCloak_"+original.name,filterMode=original.filterMode,wrapMode=original.wrapMode};
                result.SetPixels32(pixels);result.Apply(false,true);
                cache.Add(new Entry{source=original,gold=result,step=step,used=Time.frameCount,bytes=bytes});return result;
            }
            catch(Exception ex)
            {
                if(result!=null)UnityEngine.Object.Destroy(result);
                if(failed.Count<128)failed.Add(original.GetInstanceID());
                Log.WarningOnce("[NinjutsuSystem] Apparel glow could not read a texture; using tint fallback. "+ex.GetType().Name,18417348);return null;
            }
            finally
            {RenderTexture.active=active;if(readable!=null&&readable!=original)UnityEngine.Object.Destroy(readable);if(temporary!=null)RenderTexture.ReleaseTemporary(temporary);}
        }
        internal static void Apply(MaterialPropertyBlock block,PawnRenderNode node,Material material,PawnDrawParms parms)
        {
            if(block==null||!IsApparel(node)||material?.mainTexture==null||parms.Portrait||parms.Cache||parms.Statue||!BeastCloakTint.Active(parms.pawn))return;
            var b=BeastCloakAppearance.State(parms.pawn);float glow=BeastTransitionGeometry.Glow(b.mode,b.transformed,b.Transitioning,b.TransitionProgress);
            int step=Mathf.Clamp(Mathf.RoundToInt(glow*16),0,16);if(step==0)return;
            var texture=TextureFor(material.mainTexture,step);if(texture==null)return;
            block.SetTexture(mainTex,texture);
            // Both dye channels become neutral over the already gold texture.
            Color tint=Color.Lerp(parms.tint*material.color,new Color(1.2f,1.12f,1,parms.tint.a*material.color.a),step/16f);
            block.SetColor(ShaderPropertyIDs.Color,tint);block.SetColor(colorTwo,tint);
        }
    }
}
