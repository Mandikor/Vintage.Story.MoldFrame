using System;
using System.Linq;
using System.Globalization;
using HarmonyLib;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace moldframe.src.block;

[HarmonyPatch]
public sealed class BlockMoldFrameCollisionTop : Block
{
    internal int Offset => Attributes?["frameOffset"].AsInt(2) ?? 2;

    // Builds the invisible helper block code for a given height above the frame base.
    internal static AssetLocation CodeForOffset(int offset)
        => new("moldframe", offset == 1 ? "moldframe-upper" : "moldframe-collision-top");

    // Finds the frame block entity that owns this upper helper block.
    private BlockMoldFrame? GetFrame(IBlockAccessor accessor, BlockPos pos)
        => accessor.GetBlock(pos) is BlockMoldFrame frame && frame.UpperCellCount >= Offset ? frame : null;

    // Returns the portion of the frame collision geometry inside this helper cell.
    public override Cuboidf[] GetCollisionBoxes(IBlockAccessor accessor, BlockPos pos)
    {
        // Terrain collision only searches one cell below the entity.
        int offset = Offset;
        var framePos = pos.DownCopy(offset);
        if (GetFrame(accessor, framePos) is not BlockMoldFrame frame)
            return Array.Empty<Cuboidf>();

        return ClipToCell(frame.GetCollisionBoxes(accessor, framePos), offset);
    }

    // Returns the portions of the frame selection boxes inside this helper cell.
    public override Cuboidf[] GetSelectionBoxes(IBlockAccessor accessor, BlockPos pos)
    {
        int offset = Offset;
        var framePos = pos.DownCopy(offset);
        if (GetFrame(accessor, framePos) is not BlockMoldFrame frame) return Array.Empty<Cuboidf>();
        return ClipToCell(frame.GetSelectionBoxes(accessor, framePos), offset);
    }

    // Clips the supplied boxes to this cell's height and converts them to local coordinates.
    private static Cuboidf[] ClipToCell(Cuboidf[] boxes, int offset)
        => boxes.Select((box, index) => (box, index))
            .Where(entry => entry.box.Y2 > offset && entry.box.Y1 < offset + 1)
            .Select(entry => (Cuboidf)new CuboidfWithId(entry.box.X1, Math.Max(0, entry.box.Y1 - offset), entry.box.Z1,
                entry.box.X2, Math.Min(1, entry.box.Y2 - offset), entry.box.Z2)
            {
                Id = entry.index.ToString(CultureInfo.InvariantCulture)
            })
            .ToArray();

    // Normalize the hit before the game dispatches it to block, item and network handlers.
    // Redirects a hit on an upper helper cell to the original frame and mold selection.
    [HarmonyPatch(typeof(AABBIntersectionTest), nameof(AABBIntersectionTest.GetSelectedBlock),
        typeof(float), typeof(BlockFilter), typeof(bool))]
    [HarmonyPostfix]
    internal static void RedirectSelection(AABBIntersectionTest __instance, bool testCollide, BlockSelection? __result)
    {
        if (testCollide || __result?.Block is not BlockMoldFrameCollisionTop helper
            || !int.TryParse(__result.SelectionBoxId, out int index)) return;

        var framePos = __result.Position.DownCopy(helper.Offset);
        if (helper.GetFrame(__instance.bsTester.blockAccessor, framePos) is not BlockMoldFrame frame) return;
        __result.Position = framePos;
        __result.Block = frame;
        __result.HitPosition.Y += helper.Offset;
        __result.SelectionBoxIndex = index;
        __result.SelectionBoxId = null;
    }

    // Uses the clipped frame collision boxes for particles in this cell.
    public override Cuboidf[] GetParticleCollisionBoxes(IBlockAccessor accessor, BlockPos pos)
        => Array.Empty<Cuboidf>();

    // Forwards collisions on the helper cell to the frame's heat handling.
    public override void OnEntityCollide(IWorldAccessor world, Entity entity, BlockPos pos,
        BlockFacing facing, Vec3d collideSpeed, bool isImpact)
    {
        var framePos = pos.DownCopy(Offset);
        if (GetFrame(world.BlockAccessor, framePos) is { } block
            && world.BlockAccessor.GetBlockEntity(framePos) is BlockEntityMoldFrame frame)
            frame.ApplyContactHeat(world, entity, block, framePos);
        base.OnEntityCollide(world, entity, pos, facing, collideSpeed, isImpact);
    }
}
