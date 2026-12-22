using System;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using moldframe.src.block;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace moldframe.src.compat;

internal sealed class ArdynCastingCompatibility : IDisposable
{
    private static readonly System.Reflection.MethodInfo NativeCollection =
        AccessTools.Method(typeof(BlockEntityToolMold), "TryTakeContents");
    private readonly Harmony harmony = new("moldframe.compat.ardynleveling");
    internal static bool Installed { get; private set; }

    // Patches tool mold collection so Ardyn can observe successful frame extractions.
    internal void Install(ILogger logger)
    {
        try
        {
            harmony.Patch(NativeCollection,
                transpiler: new HarmonyMethod(typeof(ArdynCastingCompatibility), nameof(UseFrameCollection)));
            Installed = true;
        }
        catch (Exception exception)
        {
            Dispose();
            logger.Warning("Mold Frame: Ardyn Leveling casting integration unavailable: {0}", exception.Message);
        }
    }

    // Supplies the recorded caster when Ardyn's native mold state has no owner.
    internal static void RestorePourer(FrameMold mold)
    {
        string? pourer = mold.ArdynPourerUid ?? mold.MetalContent?.Attributes.GetString("ardyn-cast-maker");
        if (string.IsNullOrEmpty(pourer)) return;
        // Ardyn can wrap the prefix in a generated method, but its state keeps the script's original type.
        var castingType = Harmony.GetPatchInfo(NativeCollection)?.Prefixes
            .Where(p => p.PatchMethod.Name == "CastTakeBefore")
            .Select(p => p.PatchMethod.GetParameters().LastOrDefault()?.ParameterType.GetElementType()?.DeclaringType)
            .FirstOrDefault(t => t?.FullName == "ArdynContent.ReviewedActivities.ReviewedActivities");
        var stateType = castingType?.Assembly.GetType("ArdynContent.ReviewedActivities.R");
        var getRecord = stateType?.GetMethod("Record", new[] { typeof(BlockEntity) });
        if (getRecord?.ReturnType != typeof(TreeAttribute)) return;

        try
        {
            if (getRecord.Invoke(null, new object[] { mold.CastingEntity }) is TreeAttribute record
                && string.IsNullOrEmpty(record.GetString("owner")))
                record.SetString("owner", pourer);
        }
        catch (Exception exception)
        {
            mold.Api.Logger.Warning("Mold Frame: Could not restore Ardyn's cast owner: {0}", exception.GetBaseException().Message);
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
