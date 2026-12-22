using Vintagestory.API.MathTools;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;
using Vintagestory.API.Config;

namespace moldframe.src.block;

/// <summary>A native tool mold's casting rules, without independent world ticks or renderers.</summary>
public sealed class FrameMold : BlockEntityToolMold
{
    public ItemStack Mold = null!;
    // Each vanilla ingot mold item represents one cavity.
    private EmbeddedIngotMold? ingot;
    internal bool IsIngot => Mold.Block is BlockIngotMold;
    internal BlockEntity CastingEntity => ingot ?? (BlockEntity)this;
    public new int FillLevel
    {
        get => ingot?.FillLevelLeft ?? base.FillLevel;
        set
        {
            if (ingot != null) ingot.FillLevelLeft = value;
            else base.FillLevel = value;
        }
    }
    public new ItemStack? MetalContent
    {
        get => ingot == null ? base.MetalContent : ingot.ContentsLeft;
        set
        {
            if (ingot == null) base.MetalContent = value!;
            else ingot.ContentsLeft = value;
        }
    }
    public new bool Shattered => ingot?.ShatteredLeft ?? base.Shattered;
    public new bool IsHardened => ingot?.IsHardenedLeft ?? base.IsHardened;
    public new bool IsLiquid => ingot?.IsLiquidLeft ?? base.IsLiquid;
    public new bool IsFull => FillLevel >= Capacity;
    public new float Temperature => ingot?.TemperatureLeft ?? base.Temperature;
    public new bool IsHot => Temperature >= 200;

    public new bool CanReceive(ItemStack metal) => ingot == null ? base.CanReceive(metal)
        : MetalContent == null || metal.Collectible.Equals(MetalContent, metal, GlobalConstants.IgnoredStackAttributes);

    public new void ReceiveLiquidMetal(ItemStack metal, ref int amount, float temperature)
    {
        if (ingot == null) base.ReceiveLiquidMetal(metal, ref amount, temperature);
        else ingot.ReceiveLiquidMetal(metal, ref amount, temperature);
    }

    public new void CoolNow(float amountRel, OnStackToCool callback)
    {
        if (ingot == null) base.CoolNow(amountRel, callback);
        else ingot.CoolNow(amountRel, callback);
    }

    public new ItemStack[] GetStateAwareMold() => ingot?.GetStateAwareMolds() ?? base.GetStateAwareMold();
    public new ItemStack[] GetStateAwareMoldedStacks() => ingot?.GetStateAwareMoldedStacks() ?? base.GetStateAwareMoldedStacks();

    public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blocks, Dictionary<int, AssetLocation> items)
    {
        if (ingot == null) base.OnStoreCollectibleMappings(blocks, items);
        else ingot.OnStoreCollectibleMappings(blocks, items);
    }

    public override void OnLoadCollectibleMappings(IWorldAccessor world, Dictionary<int, AssetLocation> blocks,
        Dictionary<int, AssetLocation> items, int seed, bool resolveImports)
    {
        if (ingot == null) base.OnLoadCollectibleMappings(world, blocks, items, seed, resolveImports);
        else
        {
            if (ingot.ContentsLeft is { } contents && !contents.FixMapping(blocks, items, world))
            {
                ingot.ContentsLeft = null;
                ingot.FillLevelLeft = 0;
            }
        }
    }
    internal string? ProsequorPourerUid { get; set; }
    internal string? ArdynPourerUid { get; set; }

    // Persists pending XP with the mold when the frame is saved or moved.
    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        if (ingot != null)
            ingot.ToTreeAttributes(tree);
        else
            base.ToTreeAttributes(tree);
        if (ProsequorPourerUid != null) tree.SetString("moldframeProsequorPourer", ProsequorPourerUid);
        if (ArdynPourerUid != null) tree.SetString("moldframeArdynPourer", ArdynPourerUid);
    }

    // Restores pending XP independently of the mold's current stack index.
    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        if (IsIngot)
        {
            // Read before attaching so Vanilla does not create separate terrain meshes.
            ingot = new EmbeddedIngotMold { Block = Mold.Block };
            ingot.FromTreeAttributes(tree, world);
        }
        else
            base.FromTreeAttributes(tree, world);
        ProsequorPourerUid = tree.GetString("moldframeProsequorPourer");
        ArdynPourerUid = tree.GetString("moldframeArdynPourer");
    }

    // Enters the native collection method so installed casting hooks run around frame extraction.
    internal bool TryCollectWithNativeHooks(IPlayer player)
        => ingot?.Collect(player) ?? TryTakeContents(player);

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
        MetalContent = null;
        FillLevel = 0;
        return true;
    }
    // Binds the embedded mold to the frame's position and loads its casting settings.
    public void Attach(ICoreAPI api, BlockPos pos)
    {
        Api = api;
        Pos = pos;
        Block = Mold.Block;
        if (IsIngot)
        {
            ingot ??= new EmbeddedIngotMold();
            ingot.Api = api;
            ingot.Pos = pos;
            ingot.Block = Block;
            ingot.MoldLeft = Mold;
            ingot.QuantityMolds = 1;
            return;
        }
        requiredUnits = Block.Attributes["requiredUnits"].AsInt(100);
        fillHeight = Block.Attributes["fillHeight"].AsFloat(1);
        breaksWhenFilled = Block.Attributes["breaksWhenFilled"].AsBool();
    }
    public int Capacity => ingot?.RequiredUnits ?? requiredUnits;
    public float Height => fillHeight;
    public int StackHeight => BlockEntityMoldFrame.MoldHeight(Mold.Block, Api);
    public Cuboidf[] FillQuads => Block.Attributes["fillQuadsByLevel"].AsObject<Cuboidf[]>()
        ?? new[] { new Cuboidf(2, 0, 2, 14, 0, 14) };

    private sealed class EmbeddedIngotMold : BlockEntityIngotMold
    {
        internal bool Collect(IPlayer player) => TryTakeIngot(player, new Vec3d());
    }
}
