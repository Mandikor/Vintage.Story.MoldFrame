using Vintagestory.API.MathTools;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace moldframe.src.block;

/// <summary>A native tool mold's casting rules, without independent world ticks or renderers.</summary>
public sealed class FrameMold : BlockEntityToolMold
{
    public ItemStack Mold = null!;
    internal string? ProsequorPourerUid { get; set; }
    internal string? ArdynPourerUid { get; set; }

    // Persists pending XP with the mold when the frame is saved or moved.
    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        if (ProsequorPourerUid != null) tree.SetString("moldframeProsequorPourer", ProsequorPourerUid);
        if (ArdynPourerUid != null) tree.SetString("moldframeArdynPourer", ArdynPourerUid);
    }

    // Restores pending XP independently of the mold's current stack index.
    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        ProsequorPourerUid = tree.GetString("moldframeProsequorPourer");
        ArdynPourerUid = tree.GetString("moldframeArdynPourer");
    }

    // Enters the native collection method so installed casting hooks run around frame extraction.
    internal bool TryCollectWithNativeHooks(IPlayer player) => TryTakeContents(player);

    // Checks whether the cast is ready, gives it to the player and clears the mold on the server.
    internal bool CollectCasts(IPlayer player)
    {
        if (Shattered || BlockEntityMoldFrame.CollectionError(this) != null) return false;
        if (Api.Side != EnumAppSide.Server) return true;
        if (GetStateAwareMoldedStacks() is not { Length: > 0 } drops) return false;
        foreach (var drop in drops)
        {
            if (!player.InventoryManager.TryGiveItemstack(drop))
                Api.World.SpawnItemEntity(drop, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
        }
        MetalContent = null!;
        FillLevel = 0;
        return true;
    }
    // Binds the embedded mold to the frame's position and loads its casting settings.
    public void Attach(ICoreAPI api, BlockPos pos)
    {
        Api = api;
        Pos = pos;
        Block = Mold.Block;
        requiredUnits = Block.Attributes["requiredUnits"].AsInt(100);
        fillHeight = Block.Attributes["fillHeight"].AsFloat(1);
        breaksWhenFilled = Block.Attributes["breaksWhenFilled"].AsBool();
    }
    public int Capacity => requiredUnits;
    public float Height => fillHeight;
    public int StackHeight => BlockEntityMoldFrame.MoldHeight(Mold.Block, Api);
    public Cuboidf[] FillQuads => Block.Attributes["fillQuadsByLevel"].AsObject<Cuboidf[]>()
        ?? new[] { new Cuboidf(2, 0, 2, 14, 0, 14) };
}
