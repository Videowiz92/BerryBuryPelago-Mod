using System.Collections.Generic;
using System.Linq;

namespace BerryAP.Ap
{
    /// <summary>
    /// The Smoothie clue (PC document SmoothieOrder.txt) in every language the game ships. A randomized recipe has the
    /// vanilla shape: one berry x5 ("half"), then three more with 3+1+1 or 2+2+1, all from Blueberry..Peach (tiers 0-7,
    /// apworld data.random_smoothie_recipe). The vanilla line to replace is read from the game's own text table while
    /// the game runs (VanillaLine), so none of the game's text is stored here. Korean has no strings and shows English.
    /// </summary>
    public static class SmoothieText
    {
        private sealed class Lang
        {
            public string Code;        // ModText.LangCode
            public string[] Half;      // the "half" berry
            public string[] One;       // after "1"
            public string[] Few;       // after "2" / "3"
            public System.Func<string, string[], string> Format;  // (half berry, ["3 x", "1 y", "1 z"]) -> line
            public System.Func<string, int, string> Count;        // (name, n) -> item, when not "n name"
            public string Space = " ";                            // between the number and the berry
        }

        private static string Join(string[] items, string sep, string lastSep) =>
            string.Join(sep, items.Take(items.Length - 1)) + lastSep + items.Last();

        //                 Blueberry, Raspberry, Strawberry, Kiwi, Plum, Apple, Pear, Peach
        private static readonly Lang[] Langs =
        {
            new Lang { Code = "en", // en
                Few = new[] { "blueberries", "raspberries", "strawberries", "kiwis", "plums", "apples", "pears", "peaches" },
                One = new[] { "blueberry", "raspberry", "strawberry", "kiwi", "plum", "apple", "pear", "peach" },
                Format = (h, r) => "half " + h + ", " + Join(r, ", ", ", and "),
            },
            new Lang { Code = "nl", // nl
                Few = new[] { "bosbessen", "frambozen", "aardbeien", "kiwi's", "pruimen", "appels", "peren", "perziken" },
                One = new[] { "bosbes", "framboos", "aardbei", "kiwi", "pruim", "appel", "peer", "perzik" },
                Format = (h, r) => "helft " + h + ", " + Join(r, ", ", ", en "),
            },
            new Lang { Code = "fr", Space = "\u00A0", // fr (French typography: a non-breaking space after numbers)
                Few = new[] { "myrtilles", "framboises", "fraises", "kiwis", "prunes", "pommes", "poires", "pêches" },
                One = new[] { "myrtille", "framboise", "fraise", "kiwi", "prune", "pomme", "poire", "pêche" },
                Format = (h, r) => "moitié " + h + ", " + string.Join(", ", r),
            },
            new Lang { Code = "de", // de
                Few = new[] { "Blaubeeren", "Himbeeren", "Erdbeeren", "Kiwis", "Pflaumen", "Äpfel", "Birnen", "Pfirsiche" },
                One = new[] { "Blaubeere", "Himbeere", "Erdbeere", "Kiwi", "Pflaume", "Apfel", "Birne", "Pfirsich" },
                Format = (h, r) => "halbe " + h + ", " + Join(r, ", ", " und "),
            },
            new Lang { Code = "it", // it
                Few = new[] { "mirtilli", "lamponi", "fragole", "kiwi", "prugne", "mele", "pere", "pesche" },
                One = new[] { "mirtillo", "lampone", "fragola", "kiwi", "prugna", "mela", "pera", "pesca" },
                Format = (h, r) => "Metà: " + h + ". Seconda metà: " + Join(r, ", ", " e "),
            },
            new Lang { Code = "es", // es (vanilla writes the half as "5")
                Few = new[] { "moras", "frambuesas", "fresas", "kiwis", "ciruelas", "manzanas", "peras", "duraznos" },
                One = new[] { "mora", "frambuesa", "fresa", "kiwi", "ciruela", "manzana", "pera", "durazno" },
                Format = (h, r) => "5 " + h + ", " + Join(r, ", ", " y "),
            },
            new Lang { Code = "pt", // pt-BR (the half berry comes last: "... e mirtilos para completar")
                Few = new[] { "mirtilos", "framboesas", "morangos", "kiwis", "ameixas", "maçãs", "peras", "pêssegos" },
                One = new[] { "mirtilo", "framboesa", "morango", "kiwi", "ameixa", "maçã", "pera", "pêssego" },
                Format = (h, r) => string.Join(", ", r) + " e " + h + " para completar",
            },
            new Lang { Code = "pl", // pl (2-4: nominative plural)
                Few = new[] { "borówki", "maliny", "truskawki", "kiwi", "śliwki", "jabłka", "gruszki", "brzoskwinie" },
                One = new[] { "borówka", "malina", "truskawka", "kiwi", "śliwka", "jabłko", "gruszka", "brzoskwinia" },
                Format = (h, r) => "pół na pół " + h + ", " + Join(r, ", ", " i "),
            },
            new Lang { Code = "ru", // ru (half: genitive plural; 2-4: genitive singular)
                Half = new[] { "черник", "малин", "клубник", "киви", "слив", "яблок", "груш", "персиков" },
                Few = new[] { "черники", "малины", "клубники", "киви", "сливы", "яблока", "груши", "персика" },
                One = new[] { "черника", "малина", "клубника", "киви", "слива", "яблоко", "груша", "персик" },
                Format = (h, r) => "Полдес " + h + ", " + Join(r, ", ", " и "),
            },
            new Lang { Code = "uk", // uk (half: genitive singular; 2-4: nominative plural)
                Half = new[] { "чорниці", "малини", "полуниці", "ківі", "сливи", "яблука", "груші", "персика" },
                Few = new[] { "чорниці", "малини", "полуниці", "ківі", "сливи", "яблука", "груші", "персики" },
                One = new[] { "чорниця", "малина", "полуниця", "ківі", "слива", "яблуко", "груша", "персик" },
                Format = (h, r) => "половина " + h + ", " + Join(r, ", ", " і "),
            },
            new Lang { Code = "ja", // ja (counts as "3個" after the name)
                One = new[] { "ブルーベリー", "ラズベリー", "イチゴ", "キウイ", "スモモ", "リンゴ", "ナシ", "モモ" },
                Count = (name, n) => name + n + "個",
                Format = (h, r) => h + "が全体の半分、" + string.Join("、", r),
            },
            new Lang { Code = "zh", // zh-Hans (counts as "x3"; the half berry comes last)
                One = new[] { "蓝莓", "覆盆子", "草莓", "奇异果", "李子", "苹果", "梨", "桃子" },
                Count = (name, n) => name + " x" + n,
                Format = (h, r) => string.Join("、", r) + "，剩下的全放" + h,
            },
        };

        private const long SmoothieDocEntry = 293526092597223424;  // the PC's SmoothieOrder.txt in the game's string table

        /// <summary>The recipe line of the game's smoothie document in the current language (its 4th line).</summary>
        private static string VanillaLine()
        {
            try
            {
                var doc = UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase
                    .GetLocalizedStringAsync(SmoothieDocEntry).WaitForCompletion();
                var lines = (doc ?? "").Split('\n');
                return lines.Length > 3 && lines[3].Trim().Length > 0 ? lines[3].Trim() : null;
            }
            catch (System.Exception e)
            {
                Plugin.Logger.LogWarning("[AP] Could not read the smoothie document: " + e.Message);
                return null;
            }
        }

        /// <summary>(vanilla line, this seed's line) for the current language, or null if it can't be written.</summary>
        public static KeyValuePair<string, string>? Swap(int[] recipe)
        {
            var line = Line(recipe, ModText.LangCode);
            var vanilla = line != null ? VanillaLine() : null;
            return vanilla == null ? (KeyValuePair<string, string>?)null : new KeyValuePair<string, string>(vanilla, line);
        }

        /// <summary>The recipe written like the game's clue, in one language ("en", "de", ...).</summary>
        public static string Line(int[] recipe, string langCode)
        {
            int half = System.Array.IndexOf(recipe, 5);
            var rest = Enumerable.Range(0, recipe.Length).Where(t => t != half && recipe[t] > 0)
                .OrderByDescending(t => recipe[t]).ThenByDescending(t => t).ToArray();  // vanilla: "1 peach, 1 kiwi"
            if (half < 0 || half > 7 || rest.Length != 3 || rest.Any(t => t > 7))
            {
                Plugin.Logger.LogWarning("[AP] Smoothie recipe has an unexpected shape; the clue text stays vanilla");
                return null;
            }
            var l = Langs.FirstOrDefault(x => x.Code == langCode) ?? Langs[0];
            string Item(int t)
            {
                int n = recipe[t];
                return l.Count != null ? l.Count(l.One[t], n) : n + l.Space + (n == 1 ? l.One[t] : l.Few[t]);
            }
            string h = (l.Half ?? l.Few ?? l.One)[half];
            return l.Format(h, rest.Select(Item).ToArray());
        }
    }
}
