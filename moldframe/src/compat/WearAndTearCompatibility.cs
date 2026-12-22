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
    private const string IngotMoldPart = "wearandtear:IngotMoldPart";
    private const string Controller = "wearandtear:PartController";
    private const string DurabilityKey = "WearAndTear-Durability";

    // Applies the registered mold's native wear rules and signals when the frame should remove it.
    internal static bool ApplyWear(FrameMold mold, IPlayer player)
    {
        if (GetWearPart(mold) is not { } definition) return false;

        var entity = mold.CastingEntity;
        BlockEntityBehavior? controller = null;
        BlockEntityBehavior? part = null;
        try
        {
            var registry = mold.Api.ClassRegistry;
            controller = registry.CreateBlockEntityBehavior(entity, Controller);
            part = registry.CreateBlockEntityBehavior(entity, definition.Name);
            var partsProperty = controller.GetType().GetProperty("Parts");
            var durabilityProperty = part.GetType().GetProperty("Durability");
            var damage = part.GetType().GetMethod("Damage", new[] { typeof(IPlayer) });
            if (partsProperty == null || durabilityProperty?.PropertyType != typeof(float) || damage == null)
                throw new MissingMemberException("Unsupported Wear and Tear mold behavior.");

            // The controller needs an empty part list for Damage. No controller ticks,
            // room checks or world-block break handling should run for an embedded mold.
            partsProperty.SetValue(controller, (IList)Activator.CreateInstance(partsProperty.PropertyType)!);
            entity.Behaviors.Add(controller);
            // IngotMoldPart assigns its side from the behavior order. One embedded mold is the left side.
            entity.Behaviors.Add(part);
            part.Initialize(mold.Api, definition.Properties);
            var saved = mold.Mold.Attributes.GetTreeAttribute(DurabilityKey);
            float previous = saved?.GetFloat(definition.StackCode, 1f) ?? 1f;
            durabilityProperty.SetValue(part, float.IsFinite(previous) ? Math.Clamp(previous, 0f, 1f) : 1f);
            damage.Invoke(part, new object[] { player });
            float durability = (float)durabilityProperty.GetValue(part)!;
            if (!float.IsFinite(durability)) return false;
            mold.Mold.Attributes.GetOrAddTreeAttribute(DurabilityKey).SetFloat(definition.StackCode, durability);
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
            if (part != null) entity.Behaviors.Remove(part);
            if (controller != null) entity.Behaviors.Remove(controller);
        }
    }

    // Shows the saved wear of an individual mold in the frame inspection text and item tooltip.
    internal static void AppendDurability(FrameMold mold, StringBuilder text)
    {
        if (GetWearPart(mold) is not { } definition) return;
        ITreeAttribute? saved = mold.Mold.Attributes.GetTreeAttribute(DurabilityKey);
        float durability = saved?.GetFloat(definition.StackCode, 1f) ?? 1f;
        if (float.IsFinite(durability))
            text.AppendLine($"{Lang.Get("wearandtear:partname-mold")}: {Math.Clamp(durability, 0f, 1f):P0}");
    }

    private static (string Name, string StackCode, JsonObject Properties)? GetWearPart(FrameMold mold)
    {
        if (mold.BreaksWhenFilled || mold.Block?.BlockEntityBehaviors is not { } definitions
            || !definitions.Any(entry => entry.Name == Controller)) return null;

        string name = mold.IsIngot ? IngotMoldPart : MoldPart;
        string? ingotCode = mold.IsIngot ? "wearandtear:ingotmold-left" : null;
        var properties = definitions.FirstOrDefault(entry => entry.Name == name
            && (ingotCode == null || entry.properties?["Code"].AsString() == ingotCode))?.properties;
        if (properties?["Code"].AsString() is not { Length: > 0 } code
            || mold.Api?.ModLoader?.IsModEnabled(ModId) != true) return null;
        // Wear and Tear uses a shared item-stack key for a loose ingot mold from either side.
        return (name, mold.IsIngot ? "Mold" : code, properties);
    }
}
