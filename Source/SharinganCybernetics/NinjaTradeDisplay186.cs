using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public static class NinjaTradeDisplay186
    {
        // The native trade currency enum remains Silver. Only the ninja trade
        // price column uses this formatter; other money labels remain native.
        public static string PriceText(float value, string format = null)
        {
            if (!NinjaNativeTrade.Active) return GenText.ToStringMoney(value, format);
            if (format == null) format = value >= 10f || value == 0f ? "F0" : "F2";
            return value.ToString(format) + " " + (RyoEconomy.Currency?.label ?? "两");
        }
    }

    [HarmonyPatch(typeof(TradeUI),nameof(TradeUI.DrawTradeableRow))]
    public static class NinjaTraderCashDisplay186
    {
        private static void Postfix(Rect rect,Tradeable trad)
        {
            if(!NinjaNativeTrade.Active||TradeSession.giftMode||trad?.ThingDef!=RyoEconomy.Currency)return;
            // Vanilla's IsThing is false for the settlement currency, so its
            // merchant count is normally omitted. Show the real wallet, even 0.
            Rect count=new Rect(rect.xMax-70f,rect.y,65f,rect.height);
            TextAnchor previous=Text.Anchor;
            try
            {
                Text.Anchor=TextAnchor.MiddleRight;
                Widgets.Label(count,trad.CountHeldBy(Transactor.Trader).ToString());
                NinjaTooltip167.Region(count,"TraderCount".Translate());
            }
            finally{Text.Anchor=previous;}
        }
    }

    [HarmonyPatch]
    public static class NinjaTradePriceColumn186
    {
        public static MethodBase TargetMethod() => AccessTools.Method(typeof(TradeUI), "DrawPrice");
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo native = AccessTools.Method(typeof(GenText), nameof(GenText.ToStringMoney),
                new[] { typeof(float), typeof(string) });
            MethodInfo replacement = AccessTools.Method(typeof(NinjaTradeDisplay186), nameof(NinjaTradeDisplay186.PriceText));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(native))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                }
                yield return instruction;
            }
        }
    }
}
