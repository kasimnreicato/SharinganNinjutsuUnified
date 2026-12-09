using System;
using System.IO;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class GameComponent_Compatibility17Diagnostics : GameComponent
    {
        private float lastWrite = -10f;
        public GameComponent_Compatibility17Diagnostics(Game game) { }
        public override void GameComponentUpdate()
        {
            if (!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase) ||
                Time.realtimeSinceStartup - lastWrite < 2f) return;
            lastWrite = Time.realtimeSinceStartup;
            try
            {
                File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "runtime-17-log.txt"),
                    "Version=" + VersionControl.CurrentVersionString + "\nMods=" + string.Join(",", LoadedModManager.RunningMods.Select(m => m.PackageId)) +
                    "\nNativeUserData=" + Application.persistentDataPath + "\nNativeUserSaves=" +
                    (Directory.Exists(Path.Combine(Application.persistentDataPath, "Saves")) ? string.Join(";", Directory.GetFiles(Path.Combine(Application.persistentDataPath, "Saves"), "*.rws").Select(f => f + "|" + File.GetLastWriteTime(f))) : "none") +
                    "\n" + string.Join("\n", Log.Messages.Select(m => m.text)));
            }
            catch (Exception e) { Log.Warning("[QA17] Cannot write diagnostics: " + e.Message); }
        }
    }
}
