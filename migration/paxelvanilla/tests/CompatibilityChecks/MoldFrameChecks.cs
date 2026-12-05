using System.Reflection;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.API.Common.Entities;

internal static class MoldFrameChecks
{
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handle) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handle;
        return proxy;
    }
    public static void Run()
    {
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS: " + name); }
        var blocks = new Dictionary<int, Block>();
        var copper = new TestMetal { ItemId = 1, Code = new AssetLocation("game:ingot-copper") };
        var tin = new TestMetal { ItemId = 2, Code = new AssetLocation("game:ingot-tin") };
        var head = new TestMetal { ItemId = 3, Code = new AssetLocation("paxelvanilla:paxelhead-copper") };
        var bits = new TestMetal { ItemId = 4, Code = new AssetLocation("game:metalbit-copper") };
        copper.Attributes = new JsonObject(JObject.Parse("{shatteredStack:{type:'item',code:'game:metalbit-copper'}}"));
        var items = new[] { copper, tin, head, bits };
        var random = new FixedRandom();
        var dropped = new List<ItemStack>();
        BlockEntityMoldFrame? activeFrame = null;
        var access = Proxy<IBlockAccessor>((method, _) => method.Name == "GetBlockEntity" ? activeFrame : null);
        IWorldAccessor world = Proxy<IWorldAccessor>((method, args) => method.Name switch {
            "get_Side" => EnumAppSide.Server,
            "get_Rand" => random,
            "get_Blocks" => blocks.Values.ToArray(),
            "SpawnItemEntity" => RecordDrop((ItemStack)args![0]!),
            "get_BlockAccessor" => access,
            "GetBlock" => args![0] is int id ? blocks.GetValueOrDefault(id) : blocks.Values.FirstOrDefault(b => b.Code.Equals(args[0])),
            "GetItem" => args![0] is int id ? items.FirstOrDefault(i => i.Id == id) : items.FirstOrDefault(i => i.Code.Equals(args[0])),
            _ => null
        });
        object? RecordDrop(ItemStack stack) { dropped.Add(stack); return null; }
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch { "get_World" => world, "get_Side" => EnumAppSide.Server, _ => null });
        foreach (var item in items) item.Attach(api);
        var frame = new BlockEntityMoldFrame { Api = api, Pos = new BlockPos(1, 2, 3) };
        activeFrame = frame;
        foreach (string color in new[] { "blue", "red", "fire", "tan" })
        {
            var block = new TestMold { BlockId = blocks.Count + 1,
                Code = new AssetLocation("paxelvanilla:toolmold-" + color + "-fired-paxel"),
                Variant = new(new Dictionary<string, string> { ["materialtype"] = "fired", ["color"] = color }),
                Attributes = new JsonObject(JObject.Parse("{requiredUnits:300,fillHeight:2,breaksWhenFilled:" + (color != "fire" ? "true" : "false") + ",drop:{type:'item',code:'paxelvanilla:paxelhead-{metal}'}}")) };
            block.Attach(api);
            blocks[block.Id] = block;
            var mold = new FrameMold { Mold = new ItemStack(block) };
            mold.Attach(api, frame.Pos);
            frame.Molds.Add(mold);
        }
        int amount = 650;
        frame.ReceiveLiquidMetal(new ItemStack(copper), ref amount, 1100);
        Check(amount == 0 && frame.Molds.Select(m => m.FillLevel).SequenceEqual(new[] { 300, 300, 50, 0 }),
            "frame fills bottom-up using exactly 300 units per head");
        Check(frame.Molds[2].CanReceive(new ItemStack(copper)) && !frame.Molds[2].CanReceive(new ItemStack(tin)),
            "partially filled molds refuse incompatible metals");
        Check(!frame.TryRemoveMold(0, out _), "filled molds cannot be removed");
        var saved = new TreeAttribute();
        frame.WriteContents(saved);
        var restored = new BlockEntityMoldFrame { Api = api, Pos = frame.Pos };
        restored.ReadContents(saved.Clone() as ITreeAttribute ?? saved, world);
        Check(restored.Count == 4 && restored.Molds.Select(m => m.Mold.Block.Variant["color"]).SequenceEqual(new[] { "blue", "red", "fire", "tan" })
            && restored.Molds.Select(m => m.FillLevel).SequenceEqual(new[] { 300, 300, 50, 0 })
            && restored.Molds[2].Temperature == 1100,
            "save/load preserves individual colors, partial fills, and temperatures");
        // Empty a middle slot, then remove it while a partially filled mold sits above it.
        restored.Molds[1].MetalContent = null!;
        restored.Molds[1].FillLevel = 0;
        var upper = restored.Molds[2];
        Check(restored.TryRemoveMold(1, out var removed) && removed!.Block.Variant["color"] == "red"
            && restored.Count == 3 && ReferenceEquals(restored.Molds[1], upper) && upper.FillLevel == 50 && upper.Temperature == 1100,
            "middle removal slides upper molds down without changing their casting state");
        Check(restored.TryRemoveMold(2, out _) && !restored.TryRemoveMold(-1, out _) && !restored.TryRemoveMold(8, out _),
            "specific empty molds can be removed in arbitrary order; invalid slots are rejected");
        Check(frame.Molds[0].BreaksWhenFilled && !frame.Molds[2].BreaksWhenFilled,
            "single-use and reusable molds retain their native casting rules");
        copper.SetTemperature(world, frame.Molds[0].MetalContent, 20);
        Check(frame.Molds[0].IsHardened && frame.Molds[0].GetStateAwareMoldedStacks()[0].Collectible == head,
            "a hardened full mold produces the native Paxel head");
        amount = 1000;
        frame.ReceiveLiquidMetal(new ItemStack(copper), ref amount, 1100);
        Check(amount == 450 && frame.Molds.All(m => m.FillLevel == 300) && !frame.CanReceiveAny,
            "four molds cap at 1200 units and return unconsumed metal");
        var source = new ShapeElement { Name = "Mold2", FacesResolved = new[] { new ShapeElementFace { Texture = "floor" } } };
        var clone = source.Clone();
        typeof(BlockEntityMoldFrame).GetMethod("Remap", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, new object[] { new[] { clone }, 1 });
        Check(clone.FacesResolved![0].Texture == "slot1floor" && source.FacesResolved[0].Texture == "floor",
            "slot colors remap independently without modifying shared shape assets");
        frame.CoolNow(1, null!);
        Check(frame.Molds[3].Temperature == 1080 && frame.Molds[2].Temperature == 1100 && frame.IsHot,
            "weather cooling affects only the topmost mold");
        var entity = new TestEntity();
        typeof(Entity).GetProperty(nameof(Entity.Properties))!.SetValue(entity, new EntityProperties());
        var frameBlock = new BlockMoldFrame { BlockBehaviors = Array.Empty<BlockBehavior>(),
            Code = new AssetLocation("paxelvanilla:moldframe-iron") };
        var selection = new BlockSelection { Position = frame.Pos };
        blocks[10] = new BlockSmeltedContainer { BlockId = 10, Code = new AssetLocation("game:crucible-smelted") };
        var help = frameBlock.GetPlacedBlockInteractionHelp(world, selection, null!);
        var pourHelp = help.Single(h => h.ActionLangCode == "blockhelp-toolmold-pour");
        var takeHelp = help.Single(h => h.ActionLangCode == "blockhelp-toolmold-takeworkitem");
        var pickupHelp = help.Single(h => h.ActionLangCode == "blockhelp-toolmold-pickup");
        selection.SelectionBoxIndex = 1;
        Check(takeHelp.ShouldApply(takeHelp, selection, null!), "a cooled full mold offers cast collection");
        selection.SelectionBoxIndex = 4;
        Check(!takeHelp.ShouldApply(takeHelp, selection, null!) && pourHelp.GetMatchingStacks(pourHelp, selection, null!) == null,
            "a hot full mold offers neither cast collection nor more pouring into a full frame");
        var topMetal = frame.Molds[3].MetalContent;
        frame.Molds[3].MetalContent = null!;
        frame.Molds[3].FillLevel = 0;
        Check(!takeHelp.ShouldApply(takeHelp, selection, null!) && pickupHelp.ShouldApply(pickupHelp, selection, null!)
            && pourHelp.GetMatchingStacks(pourHelp, selection, null!)?.Length > 0,
            "an empty mold offers pouring and Ctrl-removal instead of cast collection");
        frame.Molds[3].MetalContent = topMetal;
        frame.Molds[3].FillLevel = 300;
        selection.SelectionBoxIndex = 0;
        Check(!takeHelp.ShouldApply(takeHelp, selection, null!) && !pickupHelp.ShouldApply(pickupHelp, selection, null!),
            "targeting the frame base offers no mold-specific removal");
        var addHelp = frameBlock.GetPlacedBlockInteractionHelp(world, selection, null!)[0];
        Check(addHelp.Itemstacks.Length > 0 && addHelp.GetMatchingStacks(addHelp, selection, null!) == null,
            "a full frame hides the add-mold interaction through the item-stack filter used by the game");
        random.Value = 0;
        frameBlock.OnEntityCollide(world, entity, frame.Pos, BlockFacing.UP, new Vec3d(), false);
        Check(entity.Damage == 0.5f && entity.Source?.Type == EnumDamageType.Fire,
            "contact with the exposed hot mold applies native fire damage");
        frame.CoolNow(25, null!);
        Check(frame.Count == 3 && frame.Molds[2].Temperature == 1100 && dropped.Count == 1
            && dropped[0].Collectible == bits && dropped[0].StackSize >= 41 && dropped[0].StackSize <= 48,
            "thermal shock destroys only the exposed mold and drops the native remaining metal bits");
        Check(addHelp.GetMatchingStacks(addHelp, selection, null!)?.Length == addHelp.Itemstacks.Length,
            "the add-mold interaction returns when a slot becomes available");
        copper.SetTemperature(world, frame.Molds[2].MetalContent, 20);
        frameBlock.OnEntityCollide(world, entity, frame.Pos, BlockFacing.UP, new Vec3d(), false);
        Check(!frame.IsHot && entity.Damage == 0.5f,
            "a cold top mold shields hotter molds below from weather and contact damage");
        frame.CoolNow(1, null!);
        Check(frame.Molds[1].Temperature == 1100, "cooling does not skip a cold top mold to reach a hot lower mold");
        foreach (float yaw in new[] { 0f, MathF.PI / 2, MathF.PI, 3 * MathF.PI / 2, -MathF.PI / 2 })
        {
            float angle = BlockEntityMoldFrame.PlacementAngle(yaw + 0.1f);
            double dot = Math.Cos(angle) * Math.Sin(yaw) - Math.Sin(angle) * Math.Cos(yaw);
            Check(Math.Abs(dot) < 0.001, "frame handles remain left/right for cardinal placement directions");
        }
        frame.Block = frameBlock;
        frame.SetOrientation(MathF.PI / 2);
        var oriented = new TreeAttribute();
        frame.ToTreeAttributes(oriented);
        var loaded = new BlockEntityMoldFrame { Api = api, Block = frameBlock };
        loaded.FromTreeAttributes(oriented, world);
        Check(Math.Abs(loaded.MeshAngle - MathF.PI / 2) < 0.001 && loaded.Count == frame.Count,
            "frame orientation and contents survive save/load together");
    }
    private sealed class FixedRandom : Random
    {
        public double Value = 0.99;
        public override double NextDouble() => Value;
    }
    private sealed class TestMold : BlockToolMold
    {
        public void Attach(ICoreAPI core) => api = core;
    }
    private sealed class TestEntity : Entity
    {
        public float Damage;
        public DamageSource? Source;
        public override bool ReceiveDamage(DamageSource source, float damage) { Source = source; Damage += damage; return true; }
    }
    private sealed class TestMetal : Item
    {
        public void Attach(ICoreAPI core) => api = core;
        public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider slots, ItemSlot slot) => 1000;
        public override float GetTemperature(IWorldAccessor world, ItemStack stack) => stack.Attributes.GetTreeAttribute("temperature")?.GetFloat("temperature") ?? 20;
        public override void SetTemperature(IWorldAccessor world, ItemStack stack, float temp, bool delayCooldown = true)
            => stack.Attributes.GetOrAddTreeAttribute("temperature").SetFloat("temperature", temp);
    }
}
