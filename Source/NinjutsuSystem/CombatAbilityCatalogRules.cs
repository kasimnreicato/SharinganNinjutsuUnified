using System;
using System.Collections.Generic;
using System.Linq;

namespace NinjutsuSystem
{
    public static class CombatAbilityCatalogRules
    {
        // Inventory membership must not depend on the automatic attack whitelist.
        public static bool IsListed(string id) => !string.IsNullOrEmpty(id) && id != "NS_SlashingDance" &&
            (id.StartsWith("NS_", StringComparison.Ordinal) || id.StartsWith("SC_", StringComparison.Ordinal));

        public static List<string> Snapshot(IEnumerable<string> owned) => (owned ?? Enumerable.Empty<string>())
            .Where(IsListed).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList();
    }
}
