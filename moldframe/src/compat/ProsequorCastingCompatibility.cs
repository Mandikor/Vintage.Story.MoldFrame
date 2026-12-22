using System;
using System.Reflection;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using moldframe.src.block;

namespace moldframe.src.compat;

/// <summary>Reports hardened casts from embedded molds to Prosequor's native XP rules.</summary>
public sealed class ProsequorCastingCompatibility : ModSystem
{
    private Action<ICoreAPI, string, string, string?, int>? emitCast;
    private System.Func<BlockEntityToolMold, string?>? targetFromTool;
    private System.Func<int, int>? ingredientsFromFill;

    /// <summary>Binds to Prosequor's casting functions when the optional mod is present.</summary>
    public override void StartServerSide(ICoreServerAPI api)
    {
        if (!api.ModLoader.IsModEnabled("prosequor")) return;
        try
        {
            var mod = api.ModLoader.GetModSystem("Prosequor.ProsequorModSystem")
                ?? throw new TypeLoadException("Prosequor.ProsequorModSystem");
            var station = mod.GetType().Assembly.GetType("Prosequor.Ability.MoldCastXpStation", throwOnError: true)!;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            targetFromTool = station.GetMethod("TargetFromTool", flags)!
                .CreateDelegate<System.Func<BlockEntityToolMold, string?>>();
            ingredientsFromFill = station.GetMethod("IngredientsFromFill", flags)!
                .CreateDelegate<System.Func<int, int>>();
            emitCast = station.GetMethod("EmitCast", flags)!
                .CreateDelegate<Action<ICoreAPI, string, string, string?, int>>();
            api.Logger.Notification("Mold Frame: Prosequor casting XP integration enabled.");
        }
        catch (Exception exception)
        {
            api.Logger.Warning("Mold Frame: Prosequor casting XP integration unavailable: {0}", exception.Message);
        }
    }

    /// <summary>Checks whether the frame can track new Prosequor casts.</summary>
    internal bool Installed => emitCast != null;

    /// <summary>Settles a pending cast once after it hardens and credits its pourer.</summary>
    internal bool Settle(FrameMold mold)
    {
        if (emitCast == null || mold.ProsequorPourerUid is not { } pourer ||
            mold.Shattered || !mold.IsFull || !mold.IsHardened) return false;
        string? target = mold.CastingEntity is BlockEntityIngotMold ingot
            ? ingot.GetStateAwareContentsLeft()?.Collectible.Code.ToString()
            : targetFromTool!(mold);
        int ingredients = ingredientsFromFill!(mold.FillLevel);
        mold.ProsequorPourerUid = null;
        emitCast(mold.Api, mold.Block.Code.ToString(), pourer, target, ingredients);
        return true;
    }
}
