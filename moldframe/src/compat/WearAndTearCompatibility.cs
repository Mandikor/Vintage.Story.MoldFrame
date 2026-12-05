using System;
using System.Collections;
using System.Linq;
using System.Text;
using moldframe.src.block;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Config;

namespace moldframe.src.compat;

internal static class WearAndTearCompatibility
{
    private const string ModId = "wearandtear";
    private const string MoldPart = "wearandtear:MoldPart";
    private const string Controller = "wearandtear:PartController";
    private const string DurabilityKey = "WearAndTear-Durability";

    // Applies the registered mold's native wear rules and signals when the frame should remove it.
    internal static bool ApplyWear(FrameMold mold, IPlayer player)
    {
        if (mold.BreaksWhenFilled || mold.Block?.BlockEntityBehaviors is not { } definitions) return false;
        var definition = definitions.FirstOrDefault(entry => entry.Name == MoldPart);
        if (definition?.properties is not { } properties
            || !definitions.Any(entry => entry.Name == Controller)
            || mold.Api?.ModLoader?.IsModEnabled(ModId) != true) return false;
        string? code = properties["Code"].AsString();
        if (string.IsNullOrEmpty(code)) return false;

        BlockEntityBehavior? controller = null;
        try
        {
            var registry = mold.Api.ClassRegistry;
            controller = registry.CreateBlockEntityBehavior(mold, Controller);
            var part = registry.CreateBlockEntityBehavior(mold, MoldPart);
            var partsProperty = controller.GetType().GetProperty("Parts");
            var durabilityProperty = part.GetType().GetProperty("Durability");
            var damage = part.GetType().GetMethod("Damage", new[] { typeof(IPlayer) });
            if (partsProperty == null || durabilityProperty?.PropertyType != typeof(float) || damage == null)
                throw new MissingMemberException("Unsupported Wear and Tear mold behavior.");

            // The controller needs an empty part list for Damage. No controller ticks,
            // room checks or world-block break handling should run for an embedded mold.
            partsProperty.SetValue(controller, (IList)Activator.CreateInstance(partsProperty.PropertyType)!);
            mold.Behaviors.Add(controller);
            part.Initialize(mold.Api, properties);
            var saved = mold.Mold.Attributes.GetTreeAttribute(DurabilityKey);
            float previous = saved?.GetFloat(code, 1f) ?? 1f;
            durabilityProperty.SetValue(part, float.IsFinite(previous) ? Math.Clamp(previous, 0f, 1f) : 1f);
            damage.Invoke(part, new object[] { player });
            float durability = (float)durabilityProperty.GetValue(part)!;
            if (!float.IsFinite(durability)) return false;
            mold.Mold.Attributes.GetOrAddTreeAttribute(DurabilityKey).SetFloat(code, durability);
            return durability <= 0f;
        }
        catch (Exception exception)
        {
            mold.Api.Logger.Warning("Mold Frame: Wear and Tear could not apply mold wear: {0}",
                exception.GetBaseException().Message);
            return false;
        }
        finally
        {
            if (controller != null) mold.Behaviors.Remove(controller);
        }
    }

    // Shows the saved wear of an individual mold in the frame inspection text and item tooltip.
    internal static void AppendDurability(FrameMold mold, StringBuilder text)
    {
        if (mold.BreaksWhenFilled || mold.Block?.BlockEntityBehaviors?.FirstOrDefault(entry => entry.Name == MoldPart)
                ?.properties?["Code"].AsString() is not { Length: > 0 } code
            || mold.Api?.ModLoader?.IsModEnabled(ModId) != true) return;
        ITreeAttribute? saved = mold.Mold.Attributes.GetTreeAttribute(DurabilityKey);
        float durability = saved?.GetFloat(code, 1f) ?? 1f;
        if (float.IsFinite(durability))
            text.AppendLine($"{Lang.Get("wearandtear:partname-mold")}: {Math.Clamp(durability, 0f, 1f):P0}");
    }
}
