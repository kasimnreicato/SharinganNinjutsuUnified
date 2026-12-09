using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public enum CombatAbilityCategory { Body, Enhancement, Ninjutsu, Ocular }
    public sealed class CombatAbilityRow
    {
        public AbilityDef def;
        public bool selfKnown, cloneKnown;
        public CombatAbilityCategory Category => CombatAbilityCatalog.Category(def.defName);
    }

    public static class CombatAbilityCatalog
    {
        public static CombatAbilityCategory Category(string id)
        {
            if (id == FlyingRaijinComboRules.AbilityId) return CombatAbilityCategory.Enhancement;
            if (ChakraAffinityUtility.IsTaijutsu(id)) return CombatAbilityCategory.Body;
            if (ShadowCloneMeleeTactics.BuffFor(id) != null || id == "NS_FireDragonClaw" || id == "NS_LightningChakraMode")
                return CombatAbilityCategory.Enhancement;
            return id.StartsWith("SC_") ? CombatAbilityCategory.Ocular : CombatAbilityCategory.Ninjutsu;
        }

        // Build on every draw: learning, large Rasengan unlocks, gate techniques and eye evolution are immediately visible.
        public static List<CombatAbilityRow> Known(Pawn source, Pawn selected)
        {
            var owners = new List<Pawn>();
            if (source != null) owners.Add(source);
            if (selected != null && selected != source) owners.Add(selected);
            Map map = source?.Map ?? selected?.Map;
            if (map != null) owners.AddRange(map.mapPawns.AllPawnsSpawned.Where(p => CloneTacticsPolicy.Source(p) == source));
            var rows = new Dictionary<string, CombatAbilityRow>();
            foreach (Pawn owner in owners.Distinct())
                foreach (Ability ability in owner.abilities?.AllAbilitiesForReading ?? new List<Ability>())
                {
                    string id = ability.def.defName;
                    if (!CombatAbilityCatalogRules.IsListed(id)) continue;
                    if (!rows.TryGetValue(id, out CombatAbilityRow row)) rows[id] = row = new CombatAbilityRow { def = ability.def };
                    if (owner == source) row.selfKnown = true;
                    else row.cloneKnown = true;
                }
            // The source's abilities also configure clones created later.
            foreach (CombatAbilityRow row in rows.Values) row.cloneKnown |= row.selfKnown;
            return rows.Values.OrderBy(row => row.Category).ThenBy(row => row.def.LabelCap.ToString()).ThenBy(row => row.def.defName).ToList();
        }
    }
}
