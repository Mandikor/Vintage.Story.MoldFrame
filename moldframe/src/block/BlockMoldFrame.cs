using System.Linq;
using System.Text;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;
using moldframe.src.compat;

namespace moldframe.src.block;

public partial class BlockMoldFrame : Block
{
    // Allows stack merging only when both frames are empty.
    public override int GetMergableQuantity(ItemStack sinkStack, ItemStack sourceStack, EnumMergePriority priority)
    {
        if (BlockEntityMoldFrame.GetPackedContents(sinkStack) != null
            || BlockEntityMoldFrame.GetPackedContents(sourceStack) != null)
            return 0;

        return base.GetMergableQuantity(sinkStack, sourceStack, priority);
    }

    // Appends the saved molds and their casting state to the item tooltip.
    public override void GetHeldItemInfo(ItemSlot slot, StringBuilder text, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(slot, text, world, withDebugInfo);
        var contents = ReadPackedFrame(world.Api, world, BlockEntityMoldFrame.GetPackedContents(slot.Itemstack));
        if (text.Length > 0 && text[text.Length - 1] != '\n') text.AppendLine();
        text.AppendLine(Lang.Get("moldframe:moldframe-item-contents", contents.Count));
        for (int i = 0; i < contents.Count; i++)
        {
            var mold = contents.Molds[i];
            if (mold.IsIngot && !withDebugInfo) continue;
            text.AppendLine(Lang.Get("moldframe:moldframe-info-slot", i + 1, contents.Count, mold.Mold.GetName()));
            WearAndTearCompatibility.AppendDurability(mold, text);
            AppendCastInfo(mold, text);
        }
        if (!withDebugInfo) AppendIngotSummary(contents.Molds, text);
    }

    internal static void AppendCastInfo(FrameMold mold, StringBuilder text)
        => text.AppendLine(CastInfo(mold));

    internal static void AppendIngotSummary(List<FrameMold> molds, StringBuilder text)
    {
        const int maxRows = 6;
        var groups = molds.Where(m => m.IsIngot).GroupBy(CastInfo).ToArray();
        if (groups.Length == 0) return;
        text.AppendLine(Lang.GetWithFallback("moldframe:moldframe-ingot-summary", "Ingot molds ({0})",
            groups.Sum(g => g.Count())));
        foreach (var group in groups.Take(maxRows))
            text.AppendLine($"{group.Count()} × {group.Key}");
        if (groups.Length > maxRows)
            text.AppendLine(Lang.GetWithFallback("moldframe:moldframe-ingot-summary-more", "{0} more ingot molds",
                groups.Skip(maxRows).Sum(g => g.Count())));
    }

    private static string CastInfo(FrameMold mold)
    {
        if (mold.MetalContent is not { } contents)
            return Lang.GetWithFallback("metalmold-blockinfo-emptymold", "0/{0} units of metal", mold.Capacity);
        string state = Lang.Get(mold.IsLiquid ? "liquid" : mold.IsHardened ? "hardened" : "soft");
        string metalKey = "material-" + contents.Collectible.Variant["metal"];
        string metal = Lang.HasTranslation(metalKey) ? Lang.Get(metalKey) : contents.GetName();
        float temperature = mold.Temperature;
        string heat = temperature < 21 ? Lang.Get("Cold") : Lang.Get("{0}°C", (int)temperature);
        return Lang.GetWithFallback("metalmold-blockinfo-unitsofmetal", "{0}/{4} units of {1} {2} ({3})",
            mold.FillLevel, state, metal, heat, mold.Capacity);
    }

    // Checks whether an entity touching the frame should take heat damage.
    public override void OnEntityCollide(IWorldAccessor world, Entity entity, BlockPos pos,
        BlockFacing facing, Vec3d collideSpeed, bool isImpact)
    {
        if (world.BlockAccessor.GetBlockEntity(pos) is BlockEntityMoldFrame frame)
            frame.ApplyContactHeat(world, entity, this, pos);
        base.OnEntityCollide(world, entity, pos, facing, collideSpeed, isImpact);
    }

    // Builds context-sensitive hints for inserting, pouring, collecting and removing molds.
    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer player)
    {
        var molds = world.Blocks.Where(b => BlockEntityMoldFrame.MoldHeight(b, world.Api) > 0).Select(b => new ItemStack(b)).ToArray();
        var crucibles = world.Blocks.OfType<BlockSmeltedContainer>().Select(b => new ItemStack(b)).ToArray();
        return [
            new WorldInteraction { ActionLangCode = "blockhelp-groundstorage-addone", MouseButton = EnumMouseButton.Right, Itemstacks = molds,
                GetMatchingStacks = (interaction, target, _) => MatchingMolds(world, target, interaction.Itemstacks) },
            new WorldInteraction { ActionLangCode = "blockhelp-toolmold-pour", MouseButton = EnumMouseButton.Right,
                HotKeyCode = "shift", Itemstacks = crucibles,
                GetMatchingStacks = (interaction, target, _) => SelectedMold(world, target) is { } mold
                    && BlockEntityMoldFrame.IsPourable(mold) ? interaction.Itemstacks : null },
            new WorldInteraction { ActionLangCode = "moldframe:blockhelp-bulk-pour", MouseButton = EnumMouseButton.Right,
                Itemstacks = crucibles,
                GetMatchingStacks = (interaction, target, _) => target.SelectionBoxIndex == 0
                    && world.BlockAccessor.GetBlockEntity(target.Position) is BlockEntityMoldFrame frame
                    && frame.Molds.Any(BlockEntityMoldFrame.IsPourable) ? interaction.Itemstacks : null },
            new WorldInteraction { ActionLangCode = "blockhelp-toolmold-takeworkitem", MouseButton = EnumMouseButton.Right, RequireFreeHand = true,
                ShouldApply = (_, target, _) => SelectedMold(world, target) is { Shattered: false, IsFull: true, IsHardened: true } },
            new WorldInteraction { ActionLangCode = "blockhelp-toolmold-pickup", MouseButton = EnumMouseButton.Right, HotKeyCode = "ctrl", RequireFreeHand = true,
                ShouldApply = (_, target, _) => SelectedMold(world, target) is { FillLevel: 0, IsHot: false, Shattered: false } },
            ..base.GetPlacedBlockInteractionHelp(world, selection, player)
        ];
    }

    // Resolves the mold addressed by the current block selection.
    private static FrameMold? SelectedMold(IWorldAccessor world, BlockSelection selection)
    {
        if (world.BlockAccessor.GetBlockEntity(selection.Position) is not BlockEntityMoldFrame frame) return null;
        return frame.GetSelectedMold(selection);
    }

    // Filters the insertion hint to molds that fit the frame's remaining capacity.
    private static ItemStack[]? MatchingMolds(IWorldAccessor world, BlockSelection selection, ItemStack[] molds)
    {
        if (world.BlockAccessor.GetBlockEntity(selection.Position) is not BlockEntityMoldFrame frame) return null;
        var fitting = molds.Where(s => frame.CanInsert(s.Block)).ToArray();
        return fitting.Length > 0 ? fitting : null;
    }

    // Let the native outline renderer highlight only the targeted selection box.
    // Enables selection of individual frame and mold boxes.
    public override bool DoPartialSelection(IWorldAccessor world, BlockPos pos) => true;

    // Returns the stack and upper-cell limits for the frame's size variant.
    internal static (int StackHeight, int UpperCells) SizeLimits(Block? block) => block?.Variant?["size"] switch
    {
        "s" => (6, 0),
        "l" => (24, 1),
        "xl" => (36, 2),
        _ => (12, 0)
    };

    internal int UpperCellCount => SizeLimits(this).UpperCells;

    // Checks that every cell required by the frame is available before placement.
    public override bool CanPlaceBlock(IWorldAccessor world, IPlayer player, BlockSelection selection, ref string failureCode)
    {
        if (!base.CanPlaceBlock(world, player, selection, ref failureCode)) return false;
        for (int offset = 1; offset <= UpperCellCount; offset++)
        {
            var upper = selection.Position.UpCopy(offset);
            if (!UpperCellIsFree(world.BlockAccessor, upper))
            {
                failureCode = "notenoughspace";
                return false;
            }
            if (player != null && !world.Claims.TryAccess(player, upper, EnumBlockAccessFlags.BuildOrBreak))
            {
                failureCode = "claimed";
                return false;
            }
        }
        return true;
    }

    // Places the upper helper blocks required by tall frames.
    public override void OnBlockPlaced(IWorldAccessor world, BlockPos pos, ItemStack? stack = null)
    {
        base.OnBlockPlaced(world, pos, stack);
        var accessor = world.BlockAccessor;
        for (int offset = 1; offset <= UpperCellCount; offset++)
        {
            var upper = pos.UpCopy(offset);
            var helper = world.GetBlock(BlockMoldFrameCollisionTop.CodeForOffset(offset));
            if (helper != null && UpperCellIsFree(accessor, upper))
                accessor.SetBlock(helper.Id, upper);
        }
    }

    // Removes the frame's upper helper blocks when the base is removed.
    public override void OnBlockRemoved(IWorldAccessor world, BlockPos pos)
    {
        base.OnBlockRemoved(world, pos);
        var accessor = world.BlockAccessor;
        for (int offset = 1; offset <= UpperCellCount; offset++)
        {
            var upper = pos.UpCopy(offset);
            if (accessor.IsValidPos(upper) && accessor.GetBlock(upper) is BlockMoldFrameCollisionTop helper
                && helper.Offset == offset)
                accessor.SetBlock(0, upper);
        }
    }

    // Checks whether an upper cell can be occupied by a frame helper.
    private static bool UpperCellIsFree(IBlockAccessor accessor, BlockPos pos)
        => accessor.IsValidPos(pos) && accessor.GetBlock(pos).Id == 0
            && accessor.GetBlock(pos, BlockLayersAccess.Fluid).Id == 0;

    // Returns the color used to highlight the selected portion of the frame.
    public override Vec4f GetSelectionColor(ICoreClientAPI capi, BlockPos pos)
    {
        var selection = capi.World.Player?.CurrentBlockSelection;
        if (capi.World.BlockAccessor.GetBlockEntity(pos) is BlockEntityMoldFrame frame
            && frame.SelectedMoldIndex(selection) >= 0)
            return new Vec4f(1f, 0.5f, 0f, 0.9f);
        return base.GetSelectionColor(capi, pos);
    }

    // Places the frame and aligns it with the player's facing.
    public override bool DoPlaceBlock(IWorldAccessor world, IPlayer player, BlockSelection selection, ItemStack stack)
    {
        bool placed = base.DoPlaceBlock(world, player, selection, stack);
        if (placed && world.BlockAccessor.GetBlockEntity(selection.Position) is BlockEntityMoldFrame frame)
            frame.SetOrientation(player.Entity.Pos.Yaw);
        return placed;
    }

    // Checks use permissions before forwarding the interaction to the frame.
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection selection)
    {
        if (!world.Claims.TryAccess(player, selection.Position, EnumBlockAccessFlags.Use)) return false;
        return world.BlockAccessor.GetBlockEntity(selection.Position) is BlockEntityMoldFrame frame
            && frame.Interact(player, selection);
    }

    // Combines the frame and individually selectable mold boxes.
    public override Cuboidf[] GetSelectionBoxes(IBlockAccessor accessor, BlockPos pos)
    {
        var frame = accessor.GetBlockEntity(pos) as BlockEntityMoldFrame;
        int count = frame?.Count ?? 0;
        var configuredBoxes = base.GetSelectionBoxes(accessor, pos);
        if (count == 0 && configuredBoxes is { Length: > 0 }) return configuredBoxes;
        var boxes = new Cuboidf[count + 1];
        // A full-height frame box would hide the individual mold boxes.
        var bounds = configuredBoxes?.FirstOrDefault();
        boxes[0] = new Cuboidf(bounds?.X1 ?? 0.03125f, bounds?.Y1 ?? 0, bounds?.Z1 ?? 0.03125f,
            bounds?.X2 ?? 0.96875f, BlockEntityMoldFrame.StackBase / 16, bounds?.Z2 ?? 0.96875f);
        if (frame != null)
        {
            int i = 0;
            foreach (var placement in FrameMoldLayout.Arrange(frame.Molds))
            {
                boxes[i + 1] = placement.Selection(frame.Molds[i].StackHeight, frame.MeshAngle);
                i++;
            }
        }
        return boxes;
    }

    // Returns the frame item with its contents packed into the drop.
    public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer player, float multiplier = 1)
        => new[] { Pack(world, pos) };

    // Returns a packed frame when the player uses the pick-block action.
    public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos) => Pack(world, pos);

    // Creates a temporary frame representation from saved item data.
    private BlockEntityMoldFrame ReadPackedFrame(ICoreAPI api, IWorldAccessor world, ITreeAttribute? saved)
    {
        var frame = new BlockEntityMoldFrame { Api = api, Block = this, Pos = new BlockPos(0, 0, 0) };
        // Resolving a stack may modify it. Item display must leave saved contents untouched.
        if (saved != null) frame.ReadContents((ITreeAttribute)saved.Clone(), world);
        return frame;
    }

    // Copies the frame's stored molds into an item stack.
    private ItemStack Pack(IWorldAccessor world, BlockPos pos)
    {
        // Always drop an empty-frame variant; its contents travel in the item attributes.
        var stack = new ItemStack(this);
        if (world.BlockAccessor.GetBlockEntity(pos) is BlockEntityMoldFrame { Count: > 0 } frame)
        {
            var contents = new TreeAttribute();
            frame.WriteContents(contents);
            stack.Attributes[BlockEntityMoldFrame.PackedContentsKey] = contents.Clone();
        }
        return stack;
    }
}
