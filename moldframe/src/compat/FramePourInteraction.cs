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

    // Returns the player who is actually pouring into this frame.
    internal static string? PourerUidFor(BlockEntityMoldFrame frame)
        => currentPour?.Frame == frame ? currentPour.PourerUid : null;

    // Requires Shift and a selected mold before starting a crucible interaction with a frame.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStart))]
    private static bool Start(ItemSlot slot, EntityAgent byEntity, BlockSelection? blockSel,
        ref EnumHandHandling handHandling, out FramePour? __state)
    {
        __state = currentPour;
        End(byEntity);
        var frame = GetFrame(byEntity, blockSel);
        if (frame == null) return true;
        if (!byEntity.Controls.ShiftKey || !CanUse(byEntity, frame))
        {
            handHandling = EnumHandHandling.PreventDefault;
            return false;
        }

        var target = frame.GetSelectedMold(blockSel);
        if (slot.Itemstack is not { } crucible || target == null)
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

    // Reuses the original target while the frame, slot and crucible still match the active pour.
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
            && pour.Frame.Molds.Contains(pour.Target))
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
    [HarmonyPatch(typeof(BlockSmeltedContainer), nameof(BlockSmeltedContainer.OnHeldInteractStep))]
    private static void AfterStep(EntityAgent byEntity, bool __result)
    {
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
    private static void Stop(EntityAgent byEntity) => End(byEntity);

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

    // Keeps the frame, crucible and selected mold fixed for the duration of a pour.
    private sealed record FramePour(BlockEntityMoldFrame Frame, ItemSlot Slot, CollectibleObject Crucible,
        FrameMold Target, string? PourerUid);
}
