using UnityEngine.Localization.Settings;

namespace BerryAP.Ap
{
    /// <summary>
    /// The mod's in-game text in every language the game ships. The sentences are the mod's own;
    /// only the game's names for things (Money, Berry Buddies, Star Orbs, ...) follow the game's translations so players
    /// recognize them. Korean has no game strings and shows English.
    /// </summary>
    public static class ModText
    {
        private enum L { En, Nl, Fr, De, It, Ja, Pl, PtBr, Ru, Es, Uk, Zh }

        private static L Lang
        {
            get
            {
                string code;
                try { code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "en"; }
                catch { code = "en"; }
                if (code.StartsWith("nl")) return L.Nl;
                if (code.StartsWith("fr")) return L.Fr;
                if (code.StartsWith("de")) return L.De;
                if (code.StartsWith("it")) return L.It;
                if (code.StartsWith("ja")) return L.Ja;
                if (code.StartsWith("pl")) return L.Pl;
                if (code.StartsWith("pt")) return L.PtBr;
                if (code.StartsWith("ru")) return L.Ru;
                if (code.StartsWith("es")) return L.Es;
                if (code.StartsWith("uk")) return L.Uk;
                if (code.StartsWith("zh")) return L.Zh;
                return L.En;
            }
        }

        private static string Pick(L l, params string[] byLang) => byLang[(int)l];

        /// <summary>"en", "nl", "fr", "de", "it", "ja", "pl", "pt", "ru", "es", "uk", "zh".</summary>
        public static string LangCode => new[] { "en", "nl", "fr", "de", "it", "ja", "pl", "pt", "ru", "es", "uk", "zh" }[(int)Lang];

        /// <summary>The small line under an item that goes to another player: "to Alice".</summary>
        public static string ToPlayer(string player)
        {
            switch (Lang)
            {
                case L.En: return "to " + player;
                case L.Nl: return "voor " + player;
                case L.Fr: return "pour " + player;
                case L.De: return "für " + player;
                case L.It: return "per " + player;
                case L.Ja: return player + " へ";
                case L.Pl: return "dla " + player;
                case L.PtBr: return "para " + player;
                case L.Ru: return "для " + player;
                case L.Es: return "para " + player;
                case L.Uk: return "для " + player;
                default: return "给 " + player;  // zh
            }
        }

        /// <summary>"Net -$130": the line under a Coin Bundle that costs more than it pays, or a Hole Tax Trap.</summary>
        public static string Net(string amount) => Pick(Lang,
            "Net {0}", "Netto {0}", "Net {0}", "Netto {0}", "Netto {0}", "さしひき {0}", "Netto {0}",
            "Líquido {0}", "Итог {0}", "Neto {0}", "Підсумок {0}", "净收益 {0}").Replace("{0}", amount);

        /// <summary>"Gain +$500": the price line of a Coin Bundle that pays more than it costs.</summary>
        public static string Gain(string amount) => Pick(Lang,
            "Gain {0}", "Winst {0}", "Gain {0}", "Gewinn {0}", "Guadagno {0}", "もうけ {0}", "Zysk {0}",
            "Ganho {0}", "Прибыль {0}", "Ganancia {0}", "Прибуток {0}", "收益 {0}").Replace("{0}", amount);

        /// <summary>A shop slot whose purchase chain isn't done yet.</summary>
        public static string MustPurchaseFirst(string item)
        {
            switch (Lang)
            {
                case L.En: return "Must purchase " + item + " first";
                case L.Nl: return "Koop eerst " + item;
                case L.Fr: return "Achetez d'abord " + item;
                case L.De: return "Kaufe zuerst " + item;
                case L.It: return "Prima acquista " + item;
                case L.Ja: return "さきに " + item + " をかってください";
                case L.Pl: return "Najpierw kup: " + item;
                case L.PtBr: return "Compre primeiro: " + item;
                case L.Ru: return "Сначала купите: " + item;
                case L.Es: return "Compra primero: " + item;
                case L.Uk: return "Спочатку купіть: " + item;
                default: return "请先购买 " + item;  // zh
            }
        }

        /// <summary>Rewind description (replaces the vanilla one, which says Upgrades reset: in AP they don't).</summary>
        public static string RewindDetail(bool growthBonus, bool propsStartDroppingOrbs)
        {
            var l = Lang;
            string start = Pick(l,
                "Start over from day one: your Money and the map reset. \nYou keep all upgrades, Berry Buddies and banked Star Orbs",
                "Begin opnieuw vanaf dag één: je geld en de kaart worden gereset. \nAlle upgrades, Bessenmaatjes en opgespaarde Sterrenbollen blijven",
                "Recommencez au premier jour : votre argent et la carte sont remis à zéro. \nVous gardez toutes vos améliorations, vos Potafruits et vos Orbétoiles en banque",
                "Fang ab Tag eins neu an: Dein Geld und die Karte werden zurückgesetzt. \nAlle Verbesserungen, Beerenkumpel und gesparten Sternblasen bleiben",
                "Ricomincia dal primo giorno: il denaro e la mappa si azzerano. \nTieni tutti i potenziamenti, le baccamiche e le sfere stellari messe da parte",
                "1にちめから やりなおし：おかねと マップが もとにもどる。\nアップグレード、ベリーバディ、ためた ほしのオーブは のこる",
                "Zacznij od pierwszego dnia: Pieniądze i mapa się resetują. \nWszystkie Ulepszenia, Jagodowi Kumpelkowie i odłożone Gwiezdne Kule zostają",
                "Recomece do primeiro dia: seu dinheiro e o mapa voltam ao início. \nVocê fica com todas as melhorias, Frutamigos e Orbes Estelares guardados",
                "Начните с первого дня: деньги и карта сбрасываются. \nВсе улучшения, ягодные дружки и отложенные звездные шары остаются",
                "Empieza de nuevo desde el primer día: el dinero y el mapa se reinician. \nConservas todas las mejoras, los frutamigos y las esferas estelares guardadas",
                "Почніть з першого дня: гроші та мапа скидаються. \nУсі покращення, ягідні друзі та відкладені зоряні кулі залишаються",
                "从第一天重新开始：钱和地图都会重置\n所有升级、鲜果小伙伴和存下的星星球都会保留");
            if (propsStartDroppingOrbs)  // prop_star_orbs: first_eat_check_only
            {
                // Goes between the two sentences of the text above.
                string orbs = Pick(l,
                    "Consumed props will@now drop Star Orbs.",
                    "Opgegeten voorwerpen laten nu Sterrenbollen vallen.",
                    "Les objets avalés donnent désormais des Orbétoiles.",
                    "Verschluckte Objekte geben jetzt Sternblasen.",
                    "Gli oggetti divorati ora lasciano sfere stellari.",
                    "たべたものが ほしのオーブを おとすようになる。",
                    "Zjedzone przedmioty dają teraz Gwiezdne Kule.",
                    "Objetos engolidos agora soltam Orbes Estelares.",
                    "Съеденные предметы теперь дают звездные шары.",
                    "Los objetos tragados ahora sueltan esferas estelares.",
                    "Поглинуті предмети тепер дають зоряні кулі.",
                    "吃掉的物品现在会掉落星星球。").Replace('@', '\n');
                int split = start.IndexOf('\n');
                string head = start.Substring(0, split).TrimEnd(), tail = start.Substring(split + 1);
                if (l == L.En) start = head + " " + orbs + " " + tail;
                else if (l == L.Zh) start = head + "。" + orbs + "\n" + tail;
                else if (l == L.Ja) start = head + orbs + "\n" + tail;
                else start = head + " " + orbs + "\n" + tail;
            }
            if (!growthBonus) return start;
            return start + Pick(l,
                ", plus +25% permanent Berry Grow Speed",
                ", plus permanent +25% Bessengroeitempo",
                ", et +25 % de vitesse de croissance des fruits pour toujours",
                ", dazu dauerhaft +25 % Beerenwachstum",
                ", più un +25% permanente alla crescita delle bacche",
                "。ベリーの そだつはやさも ずっと ＋２５％",
                ", a do tego stałe +25% do wzrostu Jagód",
                ", e ganha +25% permanente no crescimento das Frutas",
                ", плюс навсегда +25% к росту ягод",
                ", y además +25% permanente al crecimiento de bayas",
                ", а ще назавжди +25% до росту ягід",
                "，另外水果生长速度永久提升25%");
        }

        /// <summary>"Shop 3" (shop page name).</summary>
        public static string Shop(int page) => Pick(Lang,
            "Shop {0}", "Winkel {0}", "Boutique {0}", "Laden {0}", "Negozio {0}", "ショップ{0}", "Sklep {0}",
            "Loja {0}", "Магазин {0}", "Tienda {0}", "Магазин {0}", "商店{0}").Replace("{0}", page.ToString());

        /// <summary>"Unlocks Shop 4" (a Rewind that opens the next shop page).</summary>
        public static string UnlocksShop(int page) => Pick(Lang,
            "Unlocks {0}", "Ontgrendelt {0}", "Débloque {0}", "Schaltet {0} frei", "Sblocca {0}", "{0}が かいほうされる",
            "Odblokowuje {0}", "Desbloqueia {0}", "Открывает {0}", "Desbloquea {0}", "Відкриває {0}", "解锁{0}")
            .Replace("{0}", Shop(page));

        /// <summary>"Checks: 12/1739" (the save card line that replaces the game's upgrade count).</summary>
        public static string Checks(int done, int total) => Pick(Lang,
            "Checks: {0}", "Checks: {0}", "Checks : {0}", "Checks: {0}", "Check: {0}", "チェック：{0}",
            "Checki: {0}", "Checks: {0}", "Проверки: {0}", "Checks: {0}", "Перевірки: {0}", "检查点：{0}")
            .Replace("{0}", done + "/" + total);

        /// <summary>"Opens after Rewind 2" (the next, still locked shop page). Uses the game's word for Rewind.</summary>
        public static string OpensAfterRewind(int rewind) => Pick(Lang,
            "Opens after Rewind {0}", "Opent na Terugspoelen {0}", "Ouvre après Rembobinage {0}",
            "Öffnet nach Zurückspulen {0}", "Si apre dopo Riavvolgi {0}", "まきもどし{0}の あとに ひらく",
            "Otwiera się po Przewiń {0}", "Abre após Retroceder {0}", "Откроется после «Отмотать назад» {0}",
            "Se abre tras Rebobinar {0}", "Відкриється після Перемотки {0}", "回溯{0}后开放").Replace("{0}", rewind.ToString());

        // ---- Star Locked shop slots. "*" is the game's star glyph (as in its "++ *25 ++"). ----

        /// <summary>"Unlock *48": a slot that still needs its Star Orbs.</summary>
        public static string UnlockOrbs(int orbs) => Pick(Lang,
            "Unlock *{0}", "Ontgrendel *{0}", "Débloquer *{0}", "Freischalten *{0}", "Sblocca *{0}", "かいほう *{0}",
            "Odblokuj *{0}", "Desbloquear *{0}", "Открыть *{0}", "Desbloquear *{0}", "Відкрити *{0}", "解锁 *{0}")
            .Replace("*{0}", ShopOrbs.StarCost(orbs));

        /// <summary>"Locked *48": a slot whose previous slot isn't unlocked yet.</summary>
        public static string LockedOrbs(int orbs) => Pick(Lang,
            "Locked *{0}", "Vergrendeld *{0}", "Verrouillé *{0}", "Gesperrt *{0}", "Bloccato *{0}", "ロック *{0}",
            "Zablokowane *{0}", "Bloqueado *{0}", "Закрыто *{0}", "Bloqueado *{0}", "Закрито *{0}", "已锁定 *{0}")
            .Replace("*{0}", ShopOrbs.StarCost(orbs));

        public static string MustUnlockPrevious => Pick(Lang,
            "Must unlock previous slot", "Ontgrendel eerst het vorige vak", "Débloquez d'abord l'emplacement précédent",
            "Zuerst das vorherige Feld freischalten", "Prima sblocca lo slot precedente", "さきに まえの スロットを かいほうしてください",
            "Najpierw odblokuj poprzednie pole", "Desbloqueie o espaço anterior primeiro", "Сначала откройте предыдущую ячейку",
            "Desbloquea primero la casilla anterior", "Спочатку відкрийте попередню комірку", "请先解锁上一个格子");

        /// <summary>"Contains Hookshot" (item is already colored rich text).</summary>
        public static string Contains(string item) => Pick(Lang,
            "Contains {0}", "Bevat {0}", "Contient {0}", "Enthält {0}", "Contiene {0}", "なかみ: {0}", "Zawiera: {0}",
            "Contém {0}", "Содержит: {0}", "Contiene {0}", "Містить: {0}", "内含 {0}").Replace("{0}", item);

        /// <summary>"for Alice" under a locked slot's item (other languages = ToPlayer).</summary>
        public static string ForPlayer(string player) => Lang == L.En ? "for " + player : ToPlayer(player);

        // ---- dropped connection ----

        /// <summary>Title of the screen shown while the mod reconnects mid-game.</summary>
        public static string ConnectionLost => Pick(Lang,
            "CONNECTION LOST", "VERBINDING VERBROKEN", "CONNEXION PERDUE", "VERBINDUNG VERLOREN", "CONNESSIONE PERSA",
            "せつぞくが きれました", "UTRACONO POŁĄCZENIE", "CONEXÃO PERDIDA", "СОЕДИНЕНИЕ ПОТЕРЯНО", "CONEXIÓN PERDIDA",
            "З'ЄДНАННЯ ВТРАЧЕНО", "连接已断开");

        /// <summary>"Reconnecting to Archipelago... 7" (seconds before the main menu).</summary>
        public static string Reconnecting(int seconds) => Pick(Lang,
            "Reconnecting to Archipelago... {0}", "Opnieuw verbinden met Archipelago... {0}",
            "Reconnexion à Archipelago... {0}", "Verbinde erneut mit Archipelago... {0}",
            "Riconnessione ad Archipelago... {0}", "Archipelago に さいせつぞくちゅう... {0}",
            "Ponowne łączenie z Archipelago... {0}", "Reconectando ao Archipelago... {0}",
            "Переподключение к Archipelago... {0}", "Reconectando con Archipelago... {0}",
            "Повторне підключення до Archipelago... {0}", "正在重新连接 Archipelago... {0}").Replace("{0}", seconds.ToString());

        /// <summary>Shown under the title once the ending cutscene has to finish first.</summary>
        public static string BackToMenuAfterCutscene => Pick(Lang,
            "Returning to the main menu after the cutscene", "Na de tussenfilm terug naar het hoofdmenu",
            "Retour au menu principal après la cinématique", "Nach der Zwischensequenz zurück zum Hauptmenü",
            "Ritorno al menu principale dopo la scena", "ムービーの あと メインメニューに もどります",
            "Powrót do menu głównego po przerywniku", "Voltando ao menu principal após a cena",
            "Возврат в главное меню после ролика", "Volviendo al menú principal tras la escena",
            "Повернення до головного меню після ролика", "过场动画结束后返回主菜单");
    }
}
