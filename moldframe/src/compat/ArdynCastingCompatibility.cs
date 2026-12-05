using System;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using moldframe.src.block;
using Vintagestory.GameContent;

namespace moldframe.src.compat;

internal sealed class ArdynCastingCompatibility : IDisposable
{
    private readonly Harmony harmony = new("moldframe.compat.ardynleveling");
    internal static bool Installed { get; private set; }

    // Patches tool mold collection so Ardyn can observe successful frame extractions.
    internal void Install(ILogger logger)
    {
        try
        {
            harmony.Patch(AccessTools.Method(typeof(BlockEntityToolMold), "TryTakeContents"),
                transpiler: new HarmonyMethod(typeof(ArdynCastingCompatibility), nameof(UseFrameCollection)));
            Installed = true;
        }
        catch (Exception exception)
        {
            Dispose();
            logger.Warning("Mold Frame: Ardyn Leveling casting integration unavailable: {0}", exception.Message);
        }
    }

    // Removes the Ardyn collection patch and clears its installed state.
    public void Dispose()
    {
        harmony.UnpatchAll(harmony.Id);
        Installed = false;
    }

    // Routes framed molds to their own extraction logic inside the native Harmony hook chain.
    private static IEnumerable<CodeInstruction> UseFrameCollection(IEnumerable<CodeInstruction> instructions,
        ILGenerator generator)
    {
        var native = instructions.ToList();
        var standalone = generator.DefineLabel();
        native[0].labels.Add(standalone);

        // Keep the native method's Harmony hooks around the frame's collection,
        // including Ardyn's collector context and success-based XP award.
        yield return new CodeInstruction(OpCodes.Ldarg_0);
        yield return new CodeInstruction(OpCodes.Isinst, typeof(FrameMold));
        yield return new CodeInstruction(OpCodes.Brfalse, standalone);
        yield return new CodeInstruction(OpCodes.Ldarg_0);
        yield return new CodeInstruction(OpCodes.Castclass, typeof(FrameMold));
        yield return new CodeInstruction(OpCodes.Ldarg_1);
        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FrameMold), nameof(FrameMold.CollectCasts)));
        yield return new CodeInstruction(OpCodes.Ret);

        foreach (var instruction in native) yield return instruction;
    }
}
