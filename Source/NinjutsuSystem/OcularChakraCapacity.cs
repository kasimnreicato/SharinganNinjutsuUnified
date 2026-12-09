using System.Collections.Generic;
using Verse;

namespace NinjutsuSystem
{
    public static class OcularChakraCapacity
    {
        public static float EyeBonus(string defName)
        {
            switch (defName)
            {
                case "SC_SingleTomoeHediff":
                case "SC_DoubleTomoeHediff":
                case "SC_TripleTomoeHediff": return 100f;
                case "SC_MangekyoHediff":
                case "SC_BlindMangekyoHediff": return 300f;
                case "SC_EternalMangekyoHediff": return 600f;
                case "SC_RinneganHediff": return 1000f;
                default: return 0f;
            }
        }
        public static float Bonus(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return 0f;
            // Most bodies have zero, one or two affected parts. Preserve support
            // for arbitrary alien bodies without allocating a dictionary for each tick.
            BodyPartRecord first=null,second=null;float firstBonus=0,secondBonus=0;
            Dictionary<BodyPartRecord,float> extra=null;
            float unassigned = 0f;
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
            {
                float bonus = EyeBonus(hediff.def.defName);
                if (bonus <= 0f) continue;
                if (hediff.Part == null) { unassigned = System.Math.Max(unassigned, bonus); continue; }
                if (pawn.health.hediffSet.PartIsMissing(hediff.Part)) continue;
                if(first==null||first==hediff.Part){first=hediff.Part;firstBonus=System.Math.Max(firstBonus,bonus);}
                else if(second==null||second==hediff.Part){second=hediff.Part;secondBonus=System.Math.Max(secondBonus,bonus);}
                else
                {
                    if(extra==null)extra=new Dictionary<BodyPartRecord,float>();
                    extra.TryGetValue(hediff.Part,out float previous);extra[hediff.Part]=System.Math.Max(previous,bonus);
                }
            }
            float total = unassigned;
            total+=firstBonus;total+=secondBonus;
            if(extra!=null)foreach(float eye in extra.Values)total+=eye;
            return total;
        }
    }
}
