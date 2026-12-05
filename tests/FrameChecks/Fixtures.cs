using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

// Minimal stand-ins for the four optional integration points, not a replacement
// for an in-game test with xSkills Fork. Keep direct field/address reads intact:
// the checks exercise Harmony against real compiled IL, including nullable access.
namespace XLib.XEffects
{
    public static class BlockOnGettingBrokenPatch
    {
        public static EnumTool? LastTool;

        // Reads the fixture tool type and adjusts the simulated breaking time.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Prefix(IPlayer player, ItemSlot itemslot, ref float dt)
        {
            EnumTool? tool = itemslot?.Itemstack?.Item?.Tool;
            LastTool = tool;
            dt *= tool switch { EnumTool.Pickaxe => 2, EnumTool.Axe => 3, EnumTool.Shovel => 4, _ => 1 };
        }
    }

    // Stores the collectible whose tool type the fixture exposes.
    public class XLibToolBehavior(CollectibleObject collectible)
    {
        // Exposes the collectible's nullable tool type for compatibility checks.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public EnumTool? GetMiningSpeed()
        {
            if (collectible.Tool == null) return null;
            return collectible.Tool.Value;
        }
    }
}

namespace XSkills
{
    // Only the native hook's block lookup and fill delta are modeled here. The
    // callback represents xSkills' skill system, which remains an external dependency.
    public static class BlockSmeltedContainerPatch
    {
        public static Action<Vintagestory.GameContent.BlockEntityToolMold, ItemSlot, int>? Apply;
        // Invokes the simulated xSkills callback for a mold that gained metal.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void OnHeldInteractStepPostfix(ItemSlot slot, EntityAgent byEntity,
            BlockSelection blockSel, int __state)
        {
            if (byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is Vintagestory.GameContent.BlockEntityToolMold mold
                && mold.FillLevel > __state) Apply?.Invoke(mold, slot, mold.FillLevel - __state);
        }
    }
    public static class PickaxeBehavior
    {
        // Returns a fixed vein-mining tool mode for the test fixture.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Vintagestory.API.Client.SkillItem? GetToolModeItem(ItemSlot slot) =>
            new() { Code = new AssetLocation("vein") };
    }
    public class CollectingBehavior
    {
        // Returns a matching skill tool or the fixture's fallback for a Paxel.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public EnumTool? OnBlockBroken(ItemSlot slot, EnumTool skillTool)
        {
            Item tool = slot.Itemstack!.Item;
            if (skillTool == tool.Tool) return skillTool;
            if (tool.Code.Path.Contains("paxel")) return EnumTool.Shovel;
            return null;
        }
    }

    public class XSkillsToolBehavior
    {
        // Maps the active tool's type to a simulated durability skill.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public string? OnDamageItem(ItemSlot slot)
        {
            return slot.Itemstack!.Collectible.Tool switch
            {
                EnumTool.Pickaxe => "mining",
                EnumTool.Axe => "forestry",
                EnumTool.Shovel => "digging",
                _ => null
            };
        }
    }

    public static class CollectibleObjectPatch
    {
        public static int Refunds;

        // Captures a dummy block as state for the simulated collectible patch.
        public static void Prefix(out Block __state) => __state = new Block();

        // Records a simulated durability refund and restores one point on the slot's item.
        public static void Postfix(CollectibleObject __instance, Block __state,
            IWorldAccessor world, Entity byEntity, ItemSlot itemslot)
        {
            Refunds++;
            itemslot.Itemstack!.Attributes.SetInt("durability", itemslot.Itemstack.Attributes.GetInt("durability") + 1);
        }
    }
}
