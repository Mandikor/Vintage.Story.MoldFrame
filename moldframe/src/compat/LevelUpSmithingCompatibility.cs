using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.GameContent;

namespace moldframe.src.compat;

internal static class LevelUpSmithingCompatibility
{
    private static System.Func<IPlayer, ItemStack, ItemStack>? calculate;
    private static System.Action<IPlayer, string, ulong>? awardExperience;
    private static FieldInfo? enabled;
    private static FieldInfo? craftExperience;
    private static Harmony? standaloneCasting;
    private const ulong DefaultCastExperience = 10;

    // Resolves Level UP's smithing and XP functions and enables the native collection patch.
    internal static void Install(ILogger logger)
    {
        const BindingFlags staticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var smithing = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("LevelUP.Server.LevelSmithing"))
            .FirstOrDefault(type => type != null);
        var method = smithing?.GetMethod("ExecuteSmithItemCraftedCalculations", staticMembers,
            null, new[] { typeof(IPlayer), typeof(ItemStack) }, null);
        var configuration = smithing?.Assembly.GetType("LevelUP.Configuration");
        var flag = configuration?.GetField("enableLevelSmithing", staticMembers);
        var catalog = configuration?.GetField("expPerCraftSmithing", staticMembers);
        var award = smithing?.Assembly.GetType("LevelUP.Server.Experience")?.GetMethod("IncreaseExperience", staticMembers,
            null, new[] { typeof(IPlayer), typeof(string), typeof(ulong) }, null);
        if (method?.ReturnType != typeof(ItemStack) || flag?.FieldType != typeof(bool))
        {
            logger.Warning("Mold Frame: Level UP smithing integration unavailable for this version.");
            return;
        }

        try
        {
            calculate = method.CreateDelegate<System.Func<IPlayer, ItemStack, ItemStack>>();
            enabled = flag;
            if (catalog != null && award?.ReturnType == typeof(void))
            {
                awardExperience = award.CreateDelegate<System.Action<IPlayer, string, ulong>>();
                craftExperience = catalog;
            }
            InstallStandaloneCasting(logger);
            logger.Notification("Mold Frame: Level UP smithing integration enabled.");
        }
        catch (Exception exception)
        {
            Clear();
            logger.Warning("Mold Frame: Level UP smithing integration unavailable: {0}", exception.Message);
        }
    }

    // Installs the patch that applies Level UP to casts taken from standalone molds.
    private static void InstallStandaloneCasting(ILogger logger)
    {
        var patcher = new Harmony("moldframe.compat.levelup.standalone-casting");
        try
        {
            patcher.Patch(AccessTools.Method(typeof(BlockEntityToolMold), "TryTakeContents"),
                transpiler: new HarmonyMethod(typeof(LevelUpSmithingCompatibility), nameof(ApplyToStandaloneCasts)));
            standaloneCasting = patcher;
        }
        catch (Exception exception)
        {
            patcher.UnpatchAll(patcher.Id);
            logger.Warning("Mold Frame: Level UP integration for standalone molds unavailable: {0}", exception.Message);
        }
    }

    // Inserts Level UP processing after the native method resolves the completed casts.
    private static IEnumerable<CodeInstruction> ApplyToStandaloneCasts(IEnumerable<CodeInstruction> instructions)
    {
        var getCasts = AccessTools.Method(typeof(BlockEntityToolMold), nameof(BlockEntityToolMold.GetStateAwareMoldedStacks));
        var apply = AccessTools.Method(typeof(LevelUpSmithingCompatibility), nameof(ProcessStandaloneCasts));
        int matches = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(getCasts)) continue;
            matches++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Call, apply);
        }
        if (matches != 1) throw new InvalidOperationException("Unsupported native tool mold collection method.");
    }

    // Applies Level UP's smithing rules to each cast from the native collection method.
    private static ItemStack[]? ProcessStandaloneCasts(ItemStack[]? casts, BlockEntityToolMold mold, IPlayer player)
    {
        // The native method calls this only after checking for a full, hardened mold on the server.
        if (casts == null) return null;
        for (int i = 0; i < casts.Length; i++)
            casts[i] = Apply(player, casts[i], mold.Api.Logger);
        return casts;
    }

    // Applies Level UP's item calculations and awards fallback XP when the cast has no configured reward.
    internal static ItemStack Apply(IPlayer player, ItemStack cast, ILogger logger)
    {
        if (calculate == null) return cast;
        try
        {
            if (enabled?.GetValue(null) is not true) return cast;
            var result = calculate(player, cast) ?? cast;
            if (awardExperience != null && cast.StackSize > 0
                && craftExperience?.GetValue(null) is IDictionary<string, int> configured
                && !HasConfiguredExperience(configured.Keys, cast.Collectible.Code.ToString()))
                awardExperience(player, "Smithing", DefaultCastExperience * (ulong)cast.StackSize);
            return result;
        }
        catch (Exception exception)
        {
            Clear();
            logger.Warning("Mold Frame: Level UP smithing integration disabled after an error: {0}", exception.Message);
            return cast;
        }
    }

    // Checks whether an exact or wildcard XP entry matches the cast's item code.
    private static bool HasConfiguredExperience(IEnumerable<string> patterns, string code)
    {
        // Mirror Level UP's smithing catalog matching, including sublevel prefixes.
        return patterns.Any(pattern => pattern.EndsWith(code, StringComparison.Ordinal)
            || (pattern.Contains('*') && code.Contains(pattern[(pattern.IndexOf('?') + 1)..].Replace("*", ""),
                StringComparison.Ordinal)));
    }

    // Drops the cached Level UP functions and configuration references.
    internal static void Clear()
    {
        calculate = null;
        awardExperience = null;
        enabled = null;
        craftExperience = null;
    }

    // Removes the standalone collection patch and clears the Level UP references.
    internal static void Uninstall()
    {
        standaloneCasting?.UnpatchAll("moldframe.compat.levelup.standalone-casting");
        standaloneCasting = null;
        Clear();
    }
}
