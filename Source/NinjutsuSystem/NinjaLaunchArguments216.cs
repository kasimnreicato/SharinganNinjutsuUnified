using System;
using System.Collections.Concurrent;
using Verse;
namespace NinjutsuSystem
{
    // Launch arguments never change during a process. Ask the native parser
    // once per distinct flag, rather than allocating its argument list per tick.
    public static class NinjaLaunchArguments216
    {
        static readonly ConcurrentDictionary<string,bool> flags=new ConcurrentDictionary<string,bool>();
        static readonly Func<string,bool> read=GenCommandLine.CommandLineArgPassed;
        public static bool Passed(string flag)=>flags.GetOrAdd(flag,read);
    }
}
