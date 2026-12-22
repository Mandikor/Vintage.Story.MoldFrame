using System;
using System.Linq;
using System.Text;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using moldframe.src.compat;

namespace moldframe.src.block;

public partial class BlockEntityMoldFrame : BlockEntity, ILiquidMetalSink, ITemperatureSensitive
{
    internal const string PackedContentsKey = "moldframeMolds";
    internal const string OrientationKey = "frameAngle";
    private int MaxStackHeight => BlockMoldFrame.SizeLimits(Block).StackHeight;
    public const float StackBase = 1.3f;
    // Validates the mold's material and footprint and returns its required stack height.
    public static int MoldHeight(Block? block, ICoreAPI? api = null)
    {
        if (block is BlockIngotMold && block.Code is { Domain: "game" } code
            && code.Path.StartsWith("ingotmold-", StringComparison.Ordinal) && block.Variant?["type"] == "fired")
            return FrameMoldLayout.IngotHeight;
        if (block is not BlockToolMold || block.Code == null) return 0;
        // Prefer the modern material variant, falling back to the legacy clay state.
        string? material = block.Variant?["materialtype"] ?? block.Variant?["type"];
        if (material is not (null or "fired" or "burned")
            || block.CollisionBoxes is not { Length: 1 } boxes) return 0;

        var box = boxes[0];
        // The game rounds loaded box coordinates to four decimal places.
        if (!AtVoxel(box.Y1, 0)) return 0;
        if (AtVoxel(box.X1, 1) && AtVoxel(box.X2, 15) && AtVoxel(box.Z1, 1) && AtVoxel(box.Z2, 15))
            return WholeVoxelHeight(box.Y2);
        if (AtVoxel(box.X1, 0) && AtVoxel(box.X2, 16) && AtVoxel(box.Z1, 0) && AtVoxel(box.Z2, 16))
            return MoldShapeFit.Height(block, api);
        return 0;
    }

    // Rounds the mold height up to a whole number of reserved voxels.
    internal static int WholeVoxelHeight(float blockHeight)
    {
        float height = blockHeight * 16;
        if (!(height > 0 && height < int.MaxValue)) return 0;
        // Reserve the entire voxel when a mold extends partway into it.
        return Math.Max(1, (int)Math.Ceiling(height - 0.001f));
    }

    // Tests whether a model coordinate lands on the requested voxel boundary within rounding tolerance.
    private static bool AtVoxel(float coordinate, int voxel) => Math.Abs(coordinate * 16 - voxel) < 0.001f;
    public int UsedHeight => Count == 0 ? 0 : (int)(MoldOffset(Count - 1) - StackBase + 0.001f) + Molds[^1].StackHeight;
    // Checks whether the block is an eligible mold and fits the available stack height.
    public bool CanInsert(Block block) => InsertionIndex(block) >= 0;

    private int InsertionIndex(Block block)
    {
        int height = MoldHeight(block, Api);
        if (height <= 0) return -1;
        if (block is BlockIngotMold)
        {
            int index = 0;
            foreach (var placement in FrameMoldLayout.Arrange(Molds))
            {
                index++;
                if (placement.IngotSlot is >= 0 and < FrameMoldLayout.IngotsPerLayer - 1
                    && (index == Count || !Molds[index].IsIngot))
                    return index;
            }
        }
        return Fits(height) ? Count : -1;
    }

    // Loading preserves the saved order and can only extend the final layer.
    private bool CanAppendSavedMold(Block block, ICoreAPI? api)
    {
        int height = MoldHeight(block, api);
        return Fits(height) || height > 0 && block is BlockIngotMold && Count > 0
            && FrameMoldLayout.Arrange(Molds).Last().IngotSlot is >= 0 and < FrameMoldLayout.IngotsPerLayer - 1;
    }
    // Checks whether a positive mold height fits in the frame's remaining space.
    private bool Fits(int height) => height > 0 && height <= MaxStackHeight - UsedHeight;
    // Calculates the vertical offset of a mold from the heights of the molds below it.
    public float MoldOffset(int index) => FrameMoldLayout.Arrange(Molds).ElementAt(index).Y;
    public readonly List<FrameMold> Molds = new();
    private long nextFeedbackAt;
    // Shows a rate-limited client error and consumes the blocked interaction.
    private bool Blocked(string reason)
    {
        if (Api is ICoreClientAPI client)
        {
            long now = client.World.ElapsedMilliseconds;
            if (now >= nextFeedbackAt)
            {
                nextFeedbackAt = now + 2000;
                client.TriggerIngameError(this, "moldframe:moldframe-" + reason,
                    Lang.Get("moldframe:moldframe-error-" + reason));
            }
        }
        return true;
    }

    // Returns the reason an embedded mold cannot be removed.
    internal static string? RemovalError(FrameMold mold) => mold.FillLevel > 0 ? "metal"
        : mold.IsHot ? "cool" : null;

    // Returns the reason a cast is not ready to collect.
    internal static string? CollectionError(FrameMold mold) => !mold.IsFull ? "incomplete"
        : !mold.IsHardened ? "cool" : null;
    public int Count => Molds.Count;
    public float MeshAngle { get; private set; }
    // Snaps the player's yaw to the nearest quarter turn.
    public static float PlacementAngle(float yaw) => (float)(Math.Round(yaw / (Math.PI / 2)) * (Math.PI / 2));
    // Stores the snapped frame orientation and refreshes the block entity.
    public void SetOrientation(float yaw)
    {
        MeshAngle = PlacementAngle(yaw);
        Changed();
    }
    // Admission already checks the mold's fired state. The native CanReceiveAny
    // only recognizes materialtype=fired or block codes containing "burned".
    // Checks whether an unshattered mold has space for more metal.
    internal static bool IsPourable(FrameMold mold) => !mold.Shattered && !mold.IsFull;

    // Stack order is bottom-to-top, with one entry per ingot cavity.
    private IEnumerable<FrameMold> PourTargets()
    {
        if (FramePourInteraction.IsBulkPour(this)) return Molds;
        if (FramePourInteraction.TargetFor(this) is not { } target) return Molds.Where(m => !m.IsIngot);
        return Molds.Contains(target) ? new[] { target } : Array.Empty<FrameMold>();
    }

    public bool CanReceiveAny => PourTargets().Any(IsPourable);
    // Checks whether any eligible target can accept the supplied metal.
    public bool CanReceive(ItemStack metal) => PourTargets().Any(m => IsPourable(m) && m.CanReceive(metal));
    // Satisfies the liquid metal sink contract because the interaction already selects the target.
    public void BeginFill(Vec3d hitPosition) { }

    // Attaches loaded molds and starts the side-specific heat or rendering updates.
    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        foreach (var mold in Molds) mold.Attach(api, Pos);
        Rebuild();
        if (api.Side == EnumAppSide.Server)
            RegisterGameTickListener(_ =>
            {
                CheckHeatContacts();
                SettleProsequorCasts();
            }, 100);
        else
            RegisterGameTickListener(_ => UpdateRenderers(), 50);
    }

    // Restores packed molds from the placed item and refreshes the frame.
    public override void OnBlockPlaced(ItemStack? stack = null)
    {
        base.OnBlockPlaced(stack);
        if (GetPackedContents(stack) is { } contents)
            ReadContents((ITreeAttribute)contents.Clone(), Api.World);
        Rebuild();
        MarkDirty(true);
    }

    // Dispatches the player's action to mold insertion, empty mold removal or cast collection.
    public bool Interact(IPlayer player, BlockSelection selection)
    {
        ItemSlot slot = player.InventoryManager.ActiveHotbarSlot;
        int index = SelectedMoldIndex(selection);
        if (player.Entity.Controls.CtrlKey)
        {
            if (!slot.Empty || index < 0) return false;
            var mold = Molds[index];
            if (RemovalError(mold) is string removalError) return Blocked(removalError);
            if (Api.Side == EnumAppSide.Server)
            {
                if (TryRemoveMold(index, out var removed)) Give(player, removed!);
            }
            return true;
        }
        if (slot.Itemstack?.Block is Block block && block is BlockToolMold or BlockIngotMold)
        {
            int height = MoldHeight(block, Api);
            if (height == 0) return Blocked("unsupported");
            if (!CanInsert(block)) return Blocked("full");
            if (Api.Side == EnumAppSide.Server)
            {
                TryInsertMold(slot);
            }
            return true;
        }
        if (player.Entity.Controls.ShiftKey || !slot.Empty || index < 0) return false;
        var target = Molds[index];
        string? collectionError = CollectionError(target);
        if (collectionError == "incomplete") return Blocked(collectionError);
        if (Api.Side == EnumAppSide.Server && collectionError == null &&
            Api.ModLoader?.GetModSystem<ProsequorCastingCompatibility>()?.Settle(target) == true)
            MarkDirty();
        // Ardyn's early collection talent is evaluated inside the native hook.
        if (Api.Side == EnumAppSide.Server && ArdynCastingCompatibility.Installed)
            ArdynCastingCompatibility.RestorePourer(target);
        bool collected = ArdynCastingCompatibility.Installed
            ? target.TryCollectWithNativeHooks(player)
            : collectionError == null && target.CollectCasts(player);
        if (!collected) return collectionError != null && Blocked(collectionError);
        if (Api.Side == EnumAppSide.Server)
        {
            target.ProsequorPourerUid = null;
            target.ArdynPourerUid = null;
            bool wornOut = WearAndTearCompatibility.ApplyWear(target, player);
            if (target.BreaksWhenFilled || wornOut) Molds.RemoveAt(index);
            if (wornOut)
                Api.World.PlaySoundAt(new AssetLocation("sounds/block/ceramicbreak"), Pos, 0, null);
            Changed();
        }
        return true;
    }

    // Consumes one mold item and appends its block entity to the server's frame stack.
    public bool TryInsertMold(ItemSlot slot)
    {
        if (Api.Side != EnumAppSide.Server || slot.Empty) return false;
        int index = InsertionIndex(slot.Itemstack.Block);
        if (index < 0) return false;
        var mold = new FrameMold { Mold = slot.TakeOut(1) };
        mold.Attach(Api, Pos);
        Molds.Insert(index, mold);
        slot.MarkDirty();
        Changed();
        return true;
    }

    // Removes the selected empty, cool mold and returns its item stack.
    public bool TryRemoveMold(int index, out ItemStack? removed)
    {
        removed = null;
        if (index < 0 || index >= Count) return false;
        var mold = Molds[index];
        if (RemovalError(mold) != null) return false;
        removed = mold.Mold.Clone();
        Molds.RemoveAt(index);
        Changed();
        return true;
    }

    // Gives an item to the player or spawns it at the frame if it cannot be stored.
    private void Give(IPlayer player, ItemStack stack)
    {
        if (!player.InventoryManager.TryGiveItemstack(stack))
            Api.World.SpawnItemEntity(stack, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
    }

    // Transfers metal to eligible targets and marks the frame dirty when the transfer consumes metal.
    public void ReceiveLiquidMetal(ItemStack metal, ref int amount, float temperature)
    {
        if (amount <= 0) return;
        bool changed = false;
        bool server = Api?.Side == EnumAppSide.Server;
        string? pourer = server &&
            Api?.ModLoader?.GetModSystem<ProsequorCastingCompatibility>()?.Installed == true
            ? FramePourInteraction.PourerUidFor(this) : null;
        foreach (var mold in PourTargets())
        {
            if (amount <= 0) break;
            if (IsPourable(mold) && mold.CanReceive(metal))
            {
                int previousFill = mold.FillLevel;
                mold.ReceiveLiquidMetal(metal, ref amount, temperature);
                if (server && mold.FillLevel > previousFill)
                {
                    changed = true;
                    mold.ProsequorPourerUid = pourer;
                    if (ArdynCastingCompatibility.Installed
                        && FramePourInteraction.PourerUidFor(this) is { } ardynPourer)
                        mold.ArdynPourerUid = ardynPourer;
                }
                // Ardyn uses the crucible's full step budget in each native receive call.
                if (ArdynCastingCompatibility.Installed && FramePourInteraction.IsBulkPour(this)) break;
            }
        }
        if (changed) MarkDirty();
    }

    // Credits hardened molds independently, including after loading a partially cooled frame.
    private void SettleProsequorCasts()
    {
        if (Api.ModLoader?.GetModSystem<ProsequorCastingCompatibility>() is not { Installed: true } compatibility)
            return;
        bool settled = false;
        foreach (var mold in Molds)
            settled |= compatibility.Settle(mold);
        if (settled) MarkDirty();
    }
    // Refreshes the frame after a crucible interaction ends.
    public void OnPourOver() => Changed();
    // Rebuilds the frame display and marks the updated state for synchronization.
    private void Changed() { Rebuild(); MarkDirty(true); }

    // Reads the frame contents tree from an item stack, if present.
    internal static ITreeAttribute? GetPackedContents(ItemStack? stack)
        => stack?.Attributes[PackedContentsKey] as ITreeAttribute;

    // Serializes each stored mold and its casting state in stack order.
    public void WriteContents(ITreeAttribute tree)
    {
        tree.SetInt("count", Count);
        for (int i = 0; i < Count; i++)
        {
            var entry = new TreeAttribute();
            entry.SetItemstack("mold", Molds[i].Mold);
            Molds[i].ToTreeAttributes(entry);
            tree["mold" + i] = entry;
        }
    }

    // Restores valid stored molds within the frame's capacity and attaches them when possible.
    public void ReadContents(ITreeAttribute tree, IWorldAccessor world)
    {
        Molds.Clear();
        int count = Math.Clamp(tree.GetInt("count"), 0,
            MaxStackHeight / FrameMoldLayout.IngotHeight * FrameMoldLayout.IngotsPerLayer + MaxStackHeight);
        for (int i = 0; i < count; i++)
        {
            if (tree["mold" + i] is not ITreeAttribute entry) continue;
            var stack = entry.GetItemstack("mold");
            if (stack == null || !stack.ResolveBlockOrItem(world) || !CanAppendSavedMold(stack.Block, Api ?? world.Api)) continue;
            var mold = new FrameMold { Mold = stack, Block = stack.Block };
            mold.FromTreeAttributes(entry, world);
            if ((Api ?? world.Api) is { } api) mold.Attach(api, Pos);
            Molds.Add(mold);
        }
    }

    // Writes frame orientation and mold contents to the block entity's saved tree.
    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetFloat(OrientationKey, MeshAngle);
        WriteContents(tree);
    }
    // Restores frame orientation and mold contents from the saved tree.
    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
    {
        base.FromTreeAttributes(tree, world);
        MeshAngle = tree.GetFloat(OrientationKey);
        ReadContents(tree, world);
        if (Api != null)
        {
            Rebuild();
            if (Api.Side == EnumAppSide.Client) Api.World.BlockAccessor.MarkBlockDirty(Pos);
        }
    }

    // Appends the frame's mold information to the block inspection text.
    public override void GetBlockInfo(IPlayer player, StringBuilder text)
    {
        base.GetBlockInfo(player, text);
        int selected = SelectedMoldIndex(player?.CurrentBlockSelection);
        if (selected >= 0)
        {
            AppendMoldInfo(player!, text, selected, true);
            return;
        }
        for (int i = 0; i < Count; i++)
            if (!Molds[i].IsIngot) AppendMoldInfo(player!, text, i, false);
        BlockMoldFrame.AppendIngotSummary(Molds, text);
    }

    // Converts the current selection box to an index in the mold stack.
    public int SelectedMoldIndex(BlockSelection? selection)
    {
        if (selection?.Position == null || !selection.Position.Equals(Pos)) return -1;
        int index = selection.SelectionBoxIndex - 1;
        return index >= 0 && index < Count ? index : -1;
    }

    // Returns the selected mold or null when the hit is outside the mold stack.
    internal FrameMold? GetSelectedMold(BlockSelection? selection)
    {
        int index = SelectedMoldIndex(selection);
        return index < 0 ? null : Molds[index];
    }

    // Adds the mold's identity and casting state to the inspection text.
    private void AppendMoldInfo(IPlayer player, StringBuilder text, int index, bool selected)
    {
        string heading = Lang.Get("moldframe:moldframe-info-slot", index + 1, Count, Molds[index].Mold.GetName());
        text.AppendLine(selected ? "<strong>" + heading + "</strong>" : heading);
        var mold = Molds[index];
        if (mold.IsIngot) BlockMoldFrame.AppendCastInfo(mold, text);
        else mold.GetBlockInfo(player, text);
        WearAndTearCompatibility.AppendDurability(mold, text);
    }

    // Records the collectible IDs needed to save or transfer the embedded molds.
    public override void OnStoreCollectibleMappings(Dictionary<int, AssetLocation> blocks, Dictionary<int, AssetLocation> items)
    {
        base.OnStoreCollectibleMappings(blocks, items);
        foreach (var mold in Molds)
        {
            mold.Mold.Collectible.OnStoreCollectibleMappings(Api.World, new DummySlot(mold.Mold), blocks, items);
            mold.OnStoreCollectibleMappings(blocks, items);
        }
    }

    // Remaps saved collectible IDs and removes molds whose items cannot be resolved.
    public override void OnLoadCollectibleMappings(IWorldAccessor world, Dictionary<int, AssetLocation> blocks,
        Dictionary<int, AssetLocation> items, int seed, bool resolveImports)
    {
        base.OnLoadCollectibleMappings(world, blocks, items, seed, resolveImports);
        Molds.RemoveAll(m => !m.Mold.FixMapping(blocks, items, world));
        foreach (var mold in Molds)
        {
            mold.Attach(Api, Pos);
            mold.OnLoadCollectibleMappings(world, blocks, items, seed, resolveImports);
        }
        Rebuild();
    }
}
