using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using moldframe.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

internal static class CoexistenceChecks
{
    // Verifies that the Mold Frame and legacy Paxel xSkills lookups can coexist.
    public static void Run()
    {
        var bridge = typeof(BlockMoldFrame).Assembly.GetType("moldframe.src.compat.XSkillsCastingCompatibility", true)!;
        var legacy = new Harmony("moldframe.tests.legacy");
        var modern = new Harmony("moldframe.tests.coexistence");
        var postfix = AccessTools.Method(typeof(XSkills.BlockSmeltedContainerPatch), "OnHeldInteractStepPostfix");
        var oldMold = new BlockEntityMoldFrame { Pos = new BlockPos(1, 2, 3) };
        var newMold = new FrameMold { Pos = new BlockPos(1, 2, 3) };
        var method = AccessTools.Method(bridge, "GetCastingMold");
        var logger = DispatchProxy.Create<ILogger, StubProxy>();
        ((StubProxy)(object)logger).Handle = (m, args) => {
            if (m.Name.Contains("Warning")) throw new Exception("Coexistence warning: " + args![0]); return null;
        };
        try
        {
            legacy.Patch(postfix, transpiler: new HarmonyMethod(typeof(CoexistenceChecks), nameof(LegacyLookup)));
            AccessTools.Method(bridge, "Install").Invoke(null, new object[] { modern, logger });
            paxelvanilla.src.compat.XSkillsCastingCompatibility.Mold = oldMold;
            if (!ReferenceEquals(method.Invoke(null, new object?[] { null, oldMold.Pos }), oldMold))
                throw new Exception("The new adapter lost the existing Paxel adapter's lookup");
            AccessTools.Field(bridge, "castingMold").SetValue(null, newMold);
            if (!ReferenceEquals(method.Invoke(null, new object?[] { null, newMold.Pos }), newMold))
                throw new Exception("The new adapter cannot override the legacy lookup for its own frame");
            Console.WriteLine("PASS: xSkills casting lookup preserves the legacy Paxel adapter and prioritizes the standalone frame scope");
        }
        finally
        {
            modern.UnpatchAll(modern.Id); legacy.UnpatchAll(legacy.Id);
            AccessTools.Method(bridge, "Clear").Invoke(null, null);
            paxelvanilla.src.compat.XSkillsCastingCompatibility.Mold = null;
        }
    }

    // Replaces the native block lookup with the legacy test adapter.
    private static IEnumerable<CodeInstruction> LegacyLookup(IEnumerable<CodeInstruction> instructions)
    {
        var lookup = typeof(IBlockAccessor).GetMethods().Single(m => m.Name == "GetBlockEntity" && !m.IsGenericMethod
            && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(BlockPos) }));
        var replacement = AccessTools.Method(typeof(paxelvanilla.src.compat.XSkillsCastingCompatibility), "GetCastingMold");
        foreach (var instruction in instructions)
            yield return instruction.Calls(lookup)
                ? new CodeInstruction(OpCodes.Call, replacement).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction) : instruction;
    }
}

// Test fixture with the original adapter's exact runtime identity; no Paxel assembly reference.
namespace paxelvanilla.src.compat
{
    internal static class XSkillsCastingCompatibility
    {
        internal static BlockEntity? Mold;
        // Returns the legacy test mold when in scope or resolves the world block entity.
        private static BlockEntity? GetCastingMold(IBlockAccessor accessor, BlockPos pos) => Mold ?? accessor.GetBlockEntity(pos);
    }
}
