using System;
using System.Linq;
using System.Reflection;
using moldframe.src.block;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace moldframe.src.compat;

internal sealed class CarryOnPlacementCompatibility : IDisposable
{
    private object? eventBus;
    private EventInfo? restoreEvent;
    private Delegate? handler;

    // Subscribes to Carry On's event before it restores a placed frame's saved data.
    internal void Install(ICoreServerAPI api)
    {
        try
        {
            var carrySystem = api.ModLoader.GetMod("carryon")?.Systems
                .FirstOrDefault(system => system.GetType().FullName == "CarryOn.CarrySystem");
            var bus = carrySystem?.GetType().GetProperty("CarryEvents")?.GetValue(carrySystem);
            var restore = bus?.GetType().GetEvent("BeforeRestoreBlockEntityData");
            if (restore?.EventHandlerType is not { } delegateType)
            {
                api.Logger.Warning("Mold Frame: Carry On orientation integration unavailable for this version.");
                return;
            }

            var callback = new Action<BlockEntity, ITreeAttribute, bool>(PreservePlacementAngle)
                .Method.CreateDelegate(delegateType);
            restore.AddEventHandler(bus, callback);
            eventBus = bus;
            restoreEvent = restore;
            handler = callback;
        }
        catch (Exception exception)
        {
            api.Logger.Warning("Mold Frame: Carry On orientation integration unavailable: {0}", exception.Message);
        }
    }

    // Keeps the newly placed frame's angle when Carry On restores its saved state.
    private static void PreservePlacementAngle(BlockEntity blockEntity, ITreeAttribute data, bool dropped)
    {
        // Player placement already oriented the new frame. Carry On restores its saved contents next.
        if (!dropped && blockEntity is BlockEntityMoldFrame frame)
            data.SetFloat(BlockEntityMoldFrame.OrientationKey, frame.MeshAngle);
    }

    // Unsubscribes from Carry On's restore event and clears the cached references.
    public void Dispose()
    {
        if (handler != null) restoreEvent?.RemoveEventHandler(eventBus, handler);
        handler = null;
        restoreEvent = null;
        eventBus = null;
    }
}
