using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace moldframe.src.block;

public partial class BlockEntityMoldFrame
{
    private const float ContactDamageTemperature = 300;
    private readonly ConditionalWeakTable<Entity, HeatContact> heatContacts = new();

    private sealed class HeatContact
    {
        public long NextDamageAt;
    }

    // Tests contact with the hot frame and applies damage through a shared cooldown.
    internal void ApplyContactHeat(IWorldAccessor world, Entity entity, Block source, BlockPos pos)
    {
        if (world.Side != EnumAppSide.Server || ExposedTemperature <= ContactDamageTemperature) return;
        var contact = heatContacts.GetValue(entity, _ => new HeatContact());
        long now = world.ElapsedMilliseconds;
        if (now < contact.NextDamageAt) return;
        contact.NextDamageAt = now + 1000;
        entity.ReceiveDamage(new DamageSource {
            Source = EnumDamageSource.Block, SourceBlock = source,
            Type = EnumDamageType.Fire, SourcePos = pos.ToVec3d()
        }, 0.5f);
    }

    // Checks nearby entities for heat contact even when collision events do not fire.
    private void CheckHeatContacts()
    {
        if (ExposedTemperature <= ContactDamageTemperature || Block is not BlockMoldFrame block) return;
        var world = Api.World;
        var boxes = block.GetCollisionBoxes(world.BlockAccessor, Pos);
        if (boxes is not { Length: > 0 }) return;

        // Entities stop just outside collision boxes, and not every side emits a collision callback.
        const float contactMargin = 0.03f;
        var contactBoxes = boxes.Select(box => new Cuboidf(
            box.X1 - contactMargin, box.Y1, box.Z1 - contactMargin,
            box.X2 + contactMargin, box.Y2 + contactMargin, box.Z2 + contactMargin)).ToArray();
        var origin = new Vec3d(Pos.X, Pos.Y, Pos.Z);
        var center = Pos.ToVec3d().Add(0.5, 0.5, 0.5);
        foreach (var entity in world.GetEntitiesAround(center, 2, 4))
        {
            if (!entity.Alive || entity.Pos.Dimension != Pos.dimension || entity.CollisionBox == null) continue;
            var entityBox = entity.CollisionBox.ToDouble().Translate(entity.Pos.X, entity.Pos.Y, entity.Pos.Z);
            if (contactBoxes.Any(box => entityBox.Intersects(box, origin)))
                ApplyContactHeat(world, entity, block, Pos);
        }
    }

    public float ExposedTemperature => Count == 0 ? 0 : Molds[Count - 1].Temperature;
    // Carry On moves the whole stack, including hot molds under a cold top mold.
    public bool IsHot => Molds.Any(mold => mold.IsHot);

    // Cools the exposed top mold and handles any resulting shattering.
    public void CoolNow(float amountRel, OnStackToCool onStackToCoolCallback)
    {
        if (Api.Side != EnumAppSide.Server || Count == 0) return;
        var top = Molds[Count - 1];
        if (top.MetalContent == null) return;
        top.CoolNow(amountRel, onStackToCoolCallback);
        if (top.Shattered)
        {
            // Native thermal shock turns the remaining cooled metal into recoverable bits.
            foreach (var drop in top.GetStateAwareMold() ?? Array.Empty<ItemStack>())
                Api.World.SpawnItemEntity(drop, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
            foreach (var drop in top.GetStateAwareMoldedStacks() ?? Array.Empty<ItemStack>())
                Api.World.SpawnItemEntity(drop, Pos.ToVec3d().Add(0.5, 0.5, 0.5));
            Molds.RemoveAt(Count - 1);
        }
        Changed();
    }
}
