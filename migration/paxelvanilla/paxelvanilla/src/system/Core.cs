global using System.Collections.Generic;
global using Vintagestory.API.Client;
global using Vintagestory.API.Common;
using paxelvanilla.src.config;
using paxelvanilla.src.item;
using paxelvanilla.src.block;

#nullable disable

namespace paxelvanilla.src.system
{
    public class Core : ModSystem
    {
        public static ConfigClient ConfigClient { get; set; }

        public override void StartPre(ICoreAPI api)
        {

            ConfigClient = ModConfig.ReadConfig(api);
            api.ObjectCache["paxelvanilla:mining-settings"] = ConfigClient.MiningModes;
            api.World.Config.SetBool("Paxel.Mold.SingleUse", ConfigClient.MoldSingleUse);


            #region Mods

            // MOD Still Necessaries - sharpening the paxel on the grindstone
            //if (api.ModLoader.IsModEnabled("stillnecessaries") && ConfigClient.ModDependence["stillnecessaries"])
            //{
            //    api.World.Config.SetBool("Paxel.Mod.Enabled.StillNecessaries", ConfigClient.ModDependence["stillnecessaries"]);
            //}
            //else
            //{
            //    api.World.Config.SetBool("Paxel.Mod.Enabled.StillNecessaries", false );
            //}

            // MOD Helve Hammer Extensions - automatic smithing of the paxelhead
            //if (api.ModLoader.IsModEnabled("helvehammerextensions") && ConfigClient.ModDependence["helvehammerextensions"])
            //{
            //    api.World.Config.SetBool("Paxel.Mod.Enabled.HelveHammerExtensions", ConfigClient.ModDependence["helvehammerextensions"]);
            //}
            //else
            //{
            //    api.World.Config.SetBool("Paxel.Mod.Enabled.HelveHammerExtensions", false);
            //}

            #endregion

            #region Loot

            // Vanilla - paxel in cracked tool vessel
            api.World.Config.SetBool("Paxel.Loot.Enabled.CrackedVessel", ConfigClient.LootEnabled["crackedvessel"]);

            // Vanilla - paxel in old chest
            api.World.Config.SetBool("Paxel.Loot.Enabled.Ruins", ConfigClient.LootEnabled["ruins"]);

            // MOD Primitive Survival - paxel in tree hollows
            //api.World.Config.SetBool("Paxel.Loot.Enabled.PrimitiveSurvival", ConfigClient.LootEnabled["primitivesurvival"]);

            // MOD Battle Towers - paxel for each loot tier
            //api.World.Config.SetBool("Paxel.Loot.Enabled.BattleTowers", ConfigClient.LootEnabled["battletowers"]);

            #endregion

            #region Traders

            // Vanilla - selling copper, tinbronze, bismuthbronze and blackbronze paxel to trader
            api.World.Config.SetBool("Paxel.Trader.Enabled.SurvivalGoods", ConfigClient.TraderEnabled["survivalgoods"]);

            // Vanilla - buying copper, tinbronze, bismuthbronze and blackbronze paxel from trader
            api.World.Config.SetBool("Paxel.Trader.Enabled.BuildMaterials", ConfigClient.TraderEnabled["buildmaterials"]);

            // Vanilla - buying copper, tinbronze, bismuthbronze and blackbronze paxel from trader
            api.World.Config.SetBool("Paxel.Trader.Enabled.TreasureHunter", ConfigClient.TraderEnabled["treasurehunter"]);

            #endregion

            #region Paxels

            // Vanilla - recipes for all stone paxels
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Andesite", ConfigClient.RecipeEnabled["andesite"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Basalt", ConfigClient.RecipeEnabled["basalt"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Chert", ConfigClient.RecipeEnabled["chert"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Flint", ConfigClient.RecipeEnabled["flint"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Granite", ConfigClient.RecipeEnabled["granite"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Obsidian", ConfigClient.RecipeEnabled["obsidian"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Peridotite", ConfigClient.RecipeEnabled["peridotite"]);

            // Vanilla - recipes for all metal paxels
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Copper", ConfigClient.RecipeEnabled["copper"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Tinbronze", ConfigClient.RecipeEnabled["tinbronze"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Bismuthbronze", ConfigClient.RecipeEnabled["bismuthbronze"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Blackbronze", ConfigClient.RecipeEnabled["blackbronze"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Silver", ConfigClient.RecipeEnabled["silver"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Gold", ConfigClient.RecipeEnabled["gold"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Iron", ConfigClient.RecipeEnabled["iron"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Meteoriciron", ConfigClient.RecipeEnabled["meteoriciron"]);
            api.World.Config.SetBool("Paxel.Recipe.Enabled.Steel", ConfigClient.RecipeEnabled["steel"]);

            #endregion

        }

        public override void Start(ICoreAPI api)
        {
            base.Start(api);

            api.RegisterItemClass("ItemPaxelMT", typeof(ItemPaxelMT));
            api.RegisterBlockClass("PaxelMoldFrame", typeof(BlockMoldFrame));
            api.RegisterBlockClass("PaxelToolMold", typeof(BlockPaxelToolMold));
            api.RegisterBlockEntityClass("PaxelMoldFrame", typeof(BlockEntityMoldFrame));
            //api.RegisterItemClass("ItemSchematicPaxel", typeof(ItemSchematicPaxel));

            api.World.Logger.Event("started '{0}' mod", Mod.Info.Name);

        }
    }
}
