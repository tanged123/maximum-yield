using System.Collections.Generic;
using System.Linq;

namespace ModpackBalance
{
    /// <summary>
    /// Texts for the few mounts whose author left the description empty, which the hangar shows under the weapon.
    /// A text that is there is never replaced. Add a line here when the log names another mount without one.
    /// </summary>
    internal static class Descriptions
    {
        // By the mount's name, because every carrier aircraft brings a tail hook of its own. The first is the game's own text for it.
        private static readonly Dictionary<string, string> ByName = new Dictionary<string, string>
        {
            { "Tail Hook", "Required for conventional landings aboard aircraft carriers with an arrestor gear." },
        };

        private static readonly Dictionary<string, string> ByKey = new Dictionary<string, string>
        {
            { "1509_30mm_pod", "A forward-firing 30mm autocannon. Use it at close range against aircraft and light vehicles." },
            { "CFA44_ExtraBattery", "Holds 48 more rounds for the Electromagnetic Launcher. Without that launcher, it stores half as much energy again for the aircraft's other electric weapons." },
        };

        // By the missile's key. The one exception to the rule above: Vanilla Weapons takes away what the author's text promises.
        private static readonly Dictionary<string, string> Corrected = new Dictionary<string, string>
        {
            { "Su35S_R27ER", "Extended-range semi-active radar air-to-air missile. Keep the target on the aircraft's own radar until it hits. Jamming can break the lock." },
        };

        /// <summary>Fills the empty descriptions and returns how many.</summary>
        internal static int Fill(Encyclopedia book)
        {
            int filled = Correct(book);
            foreach (WeaponMount mount in Without(book))
            {
                if (!ByKey.TryGetValue(mount.jsonKey, out string text) && !ByName.TryGetValue(mount.mountName ?? "", out text)) continue;
                mount.description = text;
                filled++;
            }
            return filled;
        }

        private static int Correct(Encyclopedia book)
        {
            int changed = 0;
            foreach (MissileDefinition missile in (book.missiles ?? new List<MissileDefinition>()).Where(missile => missile != null))
            {
                if (missile.jsonKey == null || !Corrected.TryGetValue(missile.jsonKey, out string text)) continue;
                if (missile.description != text) changed++;
                missile.description = text;
                foreach (WeaponMount mount in book.weaponMounts.Where(mount => mount != null && mount.info != null && mount.info.weaponName == missile.unitName
                             && (mount.jsonKey ?? "").StartsWith(missile.jsonKey, System.StringComparison.Ordinal)))
                    mount.info.description = text;
            }
            return changed;
        }

        /// <summary>The names of the mounts that still have no text.</summary>
        internal static string Missing(Encyclopedia book)
        {
            return string.Join(", ", Without(book).Select(mount => $"{mount.mountName} ({mount.jsonKey})").OrderBy(name => name, System.StringComparer.Ordinal));
        }

        /// <summary>Mounts with a text neither of their own nor of their weapon's. Either is shown.</summary>
        private static IEnumerable<WeaponMount> Without(Encyclopedia book)
        {
            return book.weaponMounts.Where(mount => mount != null && mount.jsonKey != null && string.IsNullOrWhiteSpace(mount.description)
                && (mount.info == null || string.IsNullOrWhiteSpace(mount.info.description))).ToList();
        }
    }
}
