using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using moldframe.src.block;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace moldframe.src.compat;

[HarmonyPatch]
internal static class FramePourInteraction
{
    private static readonly ConditionalWeakTable<EntityAgent, FramePour> ActivePours = new();
    [ThreadStatic] private static FramePour? currentPour;

    // Returns the selected mold when the current interaction belongs to this frame.
    internal static FrameMold? TargetFor(BlockEntityMoldFrame frame)
        => currentPour?.Frame == frame ? currentPour.Target : null;

    internal static bool IsBulkPour(BlockEntityMoldFrame frame)
        => currentPour?.Frame == frame && currentPour.Target == null;

    // Returns the player who is actually pouring into this frame.
    internal static string? PourerUidFor(BlockEntityMoldFrame frame)
        => currentPour?.Frame == frame ? currentPour.PourerUid : null;

    // The base starts a bulk pour. A selected cavity still requires Shift.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStart))]
    private static bool Start(ItemSlot slot, EntityAgent byEntity, BlockSelection? blockSel,
        ref EnumHandHandling handHandling, out FramePour? __state)
    {
        __state = currentPour;
        End(byEntity);
        var frame = GetFrame(byEntity, blockSel);
        if (frame == null) return true;
        bool bulk = blockSel!.SelectionBoxIndex == 0;
        if (bulk && !HasLiquidMetal(byEntity, slot))
            return false;
        if ((!bulk && !byEntity.Controls.ShiftKey) || !CanUse(byEntity, frame))
        {
            handHandling = EnumHandHandling.PreventDefault;
            return false;
        }

        var target = frame.GetSelectedMold(blockSel);
        if (slot.Itemstack is not { } crucible || (!bulk && target == null))
        {
            handHandling = EnumHandHandling.PreventDefault;
            return false;
        }

        currentPour = new FramePour(frame, slot, crucible.Collectible, target,
            (byEntity as EntityPlayer)?.Player?.PlayerUID);
        ActivePours.Add(byEntity, currentPour);
        // The vanilla hand-use packet carries the hit but not the modifier keys.
        if (byEntity.World.Api is ICoreClientAPI client)
            client.Network.SendPlayerPositionPacket();
        return true;
    }

    // Keeps a single target fixed and lets a bulk pour use the current stack order.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStep))]
    private static bool Step(ItemSlot slot, EntityAgent byEntity, BlockSelection? blockSel, ref bool __result,
        out FramePour? __state)
    {
        __state = currentPour;
        var frame = GetFrame(byEntity, blockSel);
        if (!ActivePours.TryGetValue(byEntity, out var pour) && frame == null) return true;
        if (pour != null && frame == pour.Frame
            && CanUse(byEntity, pour.Frame)
            && pour.Slot == slot && pour.Crucible == slot.Itemstack?.Collectible
            && (pour.Target == null ? HasLiquidMetal(byEntity, slot) : pour.Frame.Molds.Contains(pour.Target)))
        {
            currentPour = pour;
            return true;
        }

        End(byEntity);
        __result = false;
        return false;
    }

    // Ends the frame pour when the native step declines to continue.
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    [HarmonyAfter("moldframe.compat.xskills")]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStep))]
    private static void AfterStep(EntityAgent byEntity, ref bool __result)
    {
        // The native step stops on an empty crucible before Smelter can refund metal.
        if (!__result && currentPour is { Target: null, Emptied: true } bulk
            && ActivePours.TryGetValue(byEntity, out var active) && active == bulk)
        {
            bulk.Emptied = false;
            __result = HasLiquidMetal(byEntity, bulk.Slot);
        }
        if (!__result) End(byEntity);
    }

    // Restores the previous scoped pour after the native interaction start.
    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStart))]
    private static void RestoreAfterStart(FramePour? __state) => currentPour = __state;

    // Restores the previous scoped pour after the native interaction step.
    [HarmonyFinalizer]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStep))]
    private static void RestoreAfterStep(FramePour? __state) => currentPour = __state;

    // Clears frame pour state when the player releases the interaction.
    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStop))]
    private static void Stop(EntityAgent byEntity)
    {
        if (currentPour is { Target: null } bulk
            && ActivePours.TryGetValue(byEntity, out var active) && active == bulk
            && bulk.Slot.Itemstack?.Collectible != bulk.Crucible)
        {
            bulk.Emptied = true;
            return;
        }
        End(byEntity);
    }

    // Clears frame pour state when the game cancels the interaction.
    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractCancel))]
    private static void Cancel(EntityAgent byEntity) => End(byEntity);

    // Removes the active pour, clears the crucible's animation flag and refreshes the frame.
    private static void End(EntityAgent entity)
    {
        if (!ActivePours.TryGetValue(entity, out var pour)) return;
        ActivePours.Remove(entity);
        var stack = pour.Slot.Itemstack;
        if (stack?.Collectible == pour.Crucible && stack.Attributes.HasAttribute("nowPouringEntityId"))
        {
            stack.Attributes.RemoveAttribute("nowPouringEntityId");
            pour.Slot.MarkDirty();
        }
        pour.Frame.OnPourOver();
    }

    // Resolves the frame block entity at the crucible's selection.
    private static BlockEntityMoldFrame? GetFrame(EntityAgent entity, BlockSelection? selection)
        => selection?.Position == null ? null
            : entity.World.BlockAccessor.GetBlockEntity(selection.Position) as BlockEntityMoldFrame;

    private static bool CanUse(EntityAgent entity, BlockEntityMoldFrame frame)
        => (entity as EntityPlayer)?.Player is not { } player
            || entity.World.Claims.TryAccess(player, frame.Pos, EnumBlockAccessFlags.Use);

    private static bool HasLiquidMetal(EntityAgent entity, ItemSlot slot)
    {
        if (slot.Itemstack is not { Collectible: BlockSmeltedContainer crucible } stack) return false;
        var (metal, units) = crucible.GetContents(entity.World, stack);
        return units > 0 && metal?.Collectible != null && !crucible.HasSolidifed(stack, metal, entity.World);
    }

    // A null target represents the base selection for the duration of the pour.
    private sealed record FramePour(BlockEntityMoldFrame Frame, ItemSlot Slot, CollectibleObject Crucible,
        FrameMold? Target, string? PourerUid)
    {
        internal bool Emptied { get; set; }
    }
}
