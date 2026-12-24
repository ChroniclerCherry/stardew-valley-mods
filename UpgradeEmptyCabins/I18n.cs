using StardewModdingAPI;

namespace UpgradeEmptyCabins
{
    /// <summary>Access to the translation files. Keys missing from a language fall back to default.json.</summary>
    internal static class I18n
    {
        private static ITranslationHelper Translations;

        public static void Init(ITranslationHelper translations)
        {
            Translations = translations;
        }

        private static string Get(string key, object tokens = null)
        {
            return tokens == null
                ? Translations.Get(key).ToString()
                : Translations.Get(key, tokens).ToString();
        }

        // original keys
        public static string Robin_WhichCabinQuestion() => Get("robin.whichCabinQuestion");
        public static string Robin_Hu1Materials() => Get("robin.hu1_materials");
        public static string Robin_Hu2Materials() => Get("robin.hu2_materials");
        public static string Robin_Hu3Materials() => Get("robin.hu3_materials");
        public static string Robin_Busy() => Get("robin.busy");
        public static string Menu_CancelOption() => Get("menu.cancel_option");

        // additional keys for timed upgrades
        public static string Robin_HostOnly() => Get("robin.hostOnly");
        public static string Robin_AlreadyUpgrading(string cabin, int days) => Get("robin.alreadyUpgrading", new { cabin, days });
        public static string Hud_UpgradeDone(string cabin, int level) => Get("hud.upgradeDone", new { cabin, level });
        public static string Hud_WaitingOwner(string cabin) => Get("hud.waitingOwner", new { cabin });
        public static string Hud_Cancelled(string cabin) => Get("hud.cancelled", new { cabin });
        public static string List_Upgrading(int level, int days) => Get("list.upgrading", new { level, days });
    }
}
