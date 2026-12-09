using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public readonly struct NinjaCommandGrid
    {
        public readonly float Width, Height, StepX, StepY, ContentHeight;
        public readonly int Columns;
        public readonly bool TextOnly;
        public NinjaCommandGrid(float width,float height,int columns,float gap,float labelHeight,int count,bool textOnly)
        {
            Width=width;Height=height;Columns=columns;StepX=width+gap;StepY=height+gap+labelHeight;
            ContentHeight=count==0?0:Mathf.CeilToInt(count/(float)columns)*StepY-gap;
            TextOnly=textOnly;
        }
        public Rect Tile(int index,float top=0)=>new Rect(index%Columns*StepX,top+index/Columns*StepY,Width,Height);
    }

    public static class ResponsiveNinjaCommands
    {
        private delegate GizmoResult DrawCommand(Command command,Rect tile,GizmoRenderParms parms);
        private static readonly DrawCommand drawCommand=AccessTools.MethodDelegate<DrawCommand>(AccessTools.Method(typeof(Command),"GizmoOnGUIInt"));
        // Keep a readable minimum. More entries can still be reached by scrolling.
        // Recalculate from the current viewport, including after resizing or filtering.
        public static NinjaCommandGrid Fit(float width,float height,int count,bool organize)
        {
            width=Mathf.Max(1,width);height=Mathf.Max(1,height);count=Mathf.Max(0,count);
            float labels=organize?20:0;
            for(int size=75;size>=48;size--)
            {
                int columns=Mathf.Max(1,Mathf.FloorToInt((width+12)/(size+12)));
                var grid=new NinjaCommandGrid(size,size,columns,12,labels,count,false);
                if(grid.ContentHeight<=height&&size<=width)return grid;
            }
            float textWidth=Mathf.Min(68,width);
            int textColumns=Mathf.Max(1,Mathf.FloorToInt((width+6)/(textWidth+6)));
            return new NinjaCommandGrid(textWidth,30,textColumns,6,0,count,true);
        }

        public static string ShortName(string label,int letters)
        {
            label=(label??string.Empty).Trim();
            int separator=label.IndexOf('·');
            if(separator>0&&label.Substring(0,separator).EndsWith("遁",StringComparison.Ordinal))label=label.Substring(separator+1);
            label=label.Replace("之术",string.Empty).Replace("·",string.Empty).Replace("\n",string.Empty).Trim();
            return label.Length<=letters?label:label.Substring(0,letters);
        }

        public static GizmoResult Draw(Command command,Rect tile,bool textOnly,GizmoRenderParms parms)
        {
            if(!textOnly&&tile.width==75&&tile.height==75)
                return command.GizmoOnGUI(tile.position,75,parms);

            // Draw into the real rectangle rather than scaling GUI coordinates.
            // This keeps target selection, tooltips and right-click hitboxes aligned.
            var icon=command.icon;
            var font=Text.Font;var anchor=Text.Anchor;var color=GUI.color;
            GizmoResult result;
            try
            {
                parms.shrunk=true;
                if(textOnly)command.icon=BaseContent.ClearTex;
                result=drawCommand(command,tile,parms);
                command.icon=icon;
                var ability=(command as Command_Ability)?.Ability;
                if(ability!=null)
                {
                    bool blocked=(ability.Casting||KeyBindingDefOf.QueueOrder.IsDownEvent)&&!ability.CanQueueCast;
                    if(ability.CooldownTicksRemaining>0||blocked)
                    {
                        float remaining=blocked?1:Mathf.Clamp01(ability.CooldownTicksRemaining/(float)Mathf.Max(1,ability.CooldownTicksTotal));
                        Widgets.DrawBoxSolid(new Rect(tile.x,tile.y,tile.width,tile.height*remaining),new Color(0,0,0,.48f));
                        Widgets.DrawBoxSolid(new Rect(tile.x,tile.yMax-3,tile.width*(1-remaining),3),new Color(.3f,.7f,1));
                    }
                    if(result.State==GizmoState.Interacted&&(!ability.CanCast||blocked))result=new GizmoResult(GizmoState.Clear);
                }
                Text.Font=GameFont.Tiny;Text.Anchor=TextAnchor.MiddleCenter;
                GUI.color=command.Disabled?new Color(.6f,.6f,.6f):Color.white;
                if(textOnly)
                {
                    string label=ShortName(command.LabelCap,tile.width<48?4:5);
                    if(tile.width<48&&label.Length>2)label=label.Substring(0,2)+"\n"+label.Substring(2);
                    Widgets.Label(new Rect(tile.x+2,tile.y,tile.width-4,tile.height),label);
                }
                else
                {
                    var labelRect=new Rect(tile.x,tile.yMax-17,tile.width,17);
                    Widgets.DrawBoxSolid(labelRect,new Color(.05f,.08f,.1f,.8f));
                    Widgets.Label(labelRect,ShortName(command.LabelCap,4));
                }
                return result;
            }
            finally{command.icon=icon;Text.Font=font;Text.Anchor=anchor;GUI.color=color;}
        }
    }
}
