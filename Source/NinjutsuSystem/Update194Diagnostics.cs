using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public sealed class Update194Diagnostics:MapComponent
    {
        bool done;float ready=-1;int pass,fail;
        public Update194Diagnostics(Map m):base(m){}
        void Check(bool b,string s){if(b){pass++;Log.Message("[Update194] PASS "+s);}else{fail++;Log.Error("[Update194] FAIL "+s);}}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("update194test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||!GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/ramune-194-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+12;return;}if(Time.realtimeSinceStartup<ready)return;done=true;
            try{
                bool repeat=File.Exists(Path.Combine(GenFilePaths.SaveDataFolderPath,"update-first-run-passed.txt"));
                Check(NinjaUpdates194.CurrentVersion=="2.0.194"&&NinjaUpdates194.Releases.Count==3,"versioned update definitions load and sort correctly");
                if(!repeat){
                    Check(NinjaUpdates194.AutomaticWindowsOpened==1&&Find.WindowStack.Windows.OfType<Window_NinjaUpdates194>().Count()==1,"first map opens exactly one automatic update window");
                    var window=Find.WindowStack.Windows.OfType<Window_NinjaUpdates194>().Single();window.Close();
                    Check(!NinjaUpdates194.NeedsNotice,"closing marks this version acknowledged globally");
                    File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"update-first-run-passed.txt"),"acknowledged");
                }else{
                    Check(NinjutsuMod.Settings.lastSeenUpdate194=="2.0.194","acknowledgement survives game process restart");
                    Check(NinjaUpdates194.AutomaticWindowsOpened==0&&!Find.WindowStack.Windows.OfType<Window_NinjaUpdates194>().Any(),"same version does not reopen on the next game/map");
                }
                Check(NinjaUpdates194.Open(false),"manual update-history entry opens the window");
                Check(!NinjaUpdates194.Open(false)&&Find.WindowStack.Windows.OfType<Window_NinjaUpdates194>().Count()==1,"repeated requests do not stack duplicate windows");
            }catch(Exception e){Check(false,e.ToString());}
            Log.Message($"[Update194] COMPLETE passed={pass} failed={fail}");
        }
    }
}
