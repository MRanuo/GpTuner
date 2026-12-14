using System;
using System.Collections.Generic;

namespace GpTuner
{
    /// <summary>
    /// The fourteen hunter weapons, keyed by the game's weapon type id, together with the motion list
    /// that holds their move animations.
    ///
    /// Paths follow the game's own template `hm\wp\wpNN\mot\wNN_00\wNN_00`, read out of the module
    /// at 0x143492550. Ids match SharpPluginLoader's WeaponType enum.
    ///
    /// Every weapon can have guard point frames in principle; what matters is whether the motion list
    /// carries the guard bit in mFlag1, which the table dump reveals per weapon.
    /// </summary>
    public static class WeaponCatalog
    {
        public sealed class Weapon
        {
            public int Id;
            public string Key;
            public string Name;      // Chinese display name
            public string English;
            public string LmtPath;
        }

        public static readonly Weapon[] All =
        {
            Make(0,  "gs",  "GS",  "Great Sword"),
            Make(1,  "sns", "SnS", "Sword & Shield"),
            Make(2,  "db",  "DB",  "Dual Blades"),
            Make(3,  "ls",  "LS",  "Long Sword"),
            Make(4,  "ham", "Ham", "Hammer"),
            Make(5,  "hh",  "HH",  "Hunting Horn"),
            Make(6,  "lan", "Lan", "Lance"),
            Make(7,  "gl",  "GL",  "Gunlance"),
            Make(8,  "sa",  "SA",  "Switch Axe"),
            Make(9,  "cb",  "CB",  "Charge Blade"),
            Make(10, "ig",  "IG",  "Insect Glaive"),
            Make(11, "bow", "Bow", "Bow"),
            Make(12, "hbg", "HBG", "Heavy Bowgun"),
            Make(13, "lbg", "LBG", "Light Bowgun"),
        };

        private static Weapon Make(int id, string key, string name, string english) => new Weapon
        {
            Id = id,
            Key = key,
            Name = name,
            English = english,
            LmtPath = $@"hm\wp\wp{id:00}\mot\w{id:00}_00\w{id:00}_00",
        };

        public static Weapon ByKey(string? key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                foreach (var w in All)
                    if (string.Equals(w.Key, key, StringComparison.OrdinalIgnoreCase))
                        return w;
            }

            return All[9];
        }

        public static Weapon ById(int id)
        {
            foreach (var w in All)
                if (w.Id == id)
                    return w;

            return All[9];
        }

        /// <summary>Display name for a weapon key, falling back to the key itself.</summary>
        public static string NameOf(string? key)
        {
            if (string.IsNullOrEmpty(key))
                return "?";

            foreach (var w in All)
                if (string.Equals(w.Key, key, StringComparison.OrdinalIgnoreCase))
                    return w.Name;

            return key;
        }
    }
}
