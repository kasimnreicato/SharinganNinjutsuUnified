using System;
using System.Globalization;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjaLocalization
    {
        public static string T(string key, params object[] args)
        {
            string text = key.Translate().ToString();
            return args == null || args.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, args);
        }
    }
}
