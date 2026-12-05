#nullable disable

namespace paxelvanilla.src.config
{
    public class ConfigClient
    {
        // Increment whenever the configuration schema changes. Unversioned files load as version 0.
        public const int CurrentConfigVersion = 3;
        public int ConfigVersion;
        public bool MoldSingleUse = true;
        public MiningModeConfig MiningModes = new();

        public Dictionary<string, bool> RecipeEnabled = new()
        {
            // Vanilla Stone Types
            { "andesite", true },
            { "basalt", true },
            { "chert", true },
            { "granite", true },
            { "peridotite", true },
            { "flint", true },
            { "obsidian", true },

            // Vanilla Metal Types
            { "copper", true },
            { "tinbronze", true },
            { "bismuthbronze", true },
            { "blackbronze", true },
            { "silver", true },
            { "gold", true },
            { "iron", true },
            { "meteoriciron", true },
            { "steel", true },
        };

        public Dictionary<string, bool> LootEnabled = new()
        {
            { "crackedvessel", true },
            { "ruins", true },
        };

        public Dictionary<string, bool> TraderEnabled = new()
        {
            { "buildmaterials", true },
            { "survivalgoods", true },
            { "treasurehunter", true }
        };

        public ConfigClient() { }

        public ConfigClient(ConfigClient previousConfig)
        {
            ConfigVersion = CurrentConfigVersion;
            MoldSingleUse = previousConfig?.MoldSingleUse ?? true;
            MiningModes = new MiningModeConfig(previousConfig?.MiningModes);
            Merge(RecipeEnabled, previousConfig?.RecipeEnabled);
            Merge(LootEnabled, previousConfig?.LootEnabled);
            Merge(TraderEnabled, previousConfig?.TraderEnabled);
        }

        // Takes over all values that exist in the previous config; missing keys keep their default value.
        private static void Merge(Dictionary<string, bool> target, Dictionary<string, bool> previous)
        {
            if (previous == null) return;

            foreach (string key in new List<string>(target.Keys))
            {
                if (previous.TryGetValue(key, out bool value))
                {
                    target[key] = value;
                }
            }
        }
    }
}
