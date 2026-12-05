#nullable disable

namespace paxelvanilla.src.config
{
    static class ModConfig
    {
        private const string jsonConfig = "Paxel_Vanilla_Config.json";

        public static ConfigClient ReadConfig(ICoreAPI api)
        {
            ConfigClient previousConfig;

            try
            {
                previousConfig = LoadConfig(api);
            }
            catch (System.Exception exception)
            {
                api.Logger.Warning("Could not read {0}; using defaults: {1}", jsonConfig, exception.Message);
                previousConfig = null;
            }

            // Normalize even current files so deleted keys and null sections are repaired.
            // Return exactly the instance that is saved and used for this session.
            ConfigClient config = Normalize(previousConfig);
            api.StoreModConfig(config, jsonConfig);
            return config;
        }

        public static void WriteConfig(ICoreAPI api, ConfigClient config) => api.StoreModConfig(Normalize(config), jsonConfig);

        private static ConfigClient Normalize(ConfigClient previousConfig)
        {
            if (previousConfig != null && previousConfig.ConfigVersion > ConfigClient.CurrentConfigVersion)
            {
                throw new System.InvalidOperationException("The Paxel configuration was written by a newer mod version and cannot be downgraded safely.");
            }

            return new ConfigClient(previousConfig);
        }

        private static ConfigClient LoadConfig(ICoreAPI api)
        {
            return api.LoadModConfig<ConfigClient>(jsonConfig);
        }

    }

}
