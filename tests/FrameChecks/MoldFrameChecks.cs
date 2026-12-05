using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using moldframe.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Vintagestory.API.Common.Entities;

internal static class MoldFrameChecks
{
    private static int nativeCollections;
    private static IPlayerInventoryManager? testInventory;

    // Supplies the mock inventory when the test player collects a cast.
    private static bool GetTestInventory(ref IPlayerInventoryManager __result)
    {
        __result = testInventory!;
        return false;
    }

    // Counts successful native collection callbacks for emptied frame molds.
    private static void ObserveNativeCollection(BlockEntityToolMold __instance, bool __result)
    {
        if (__instance is FrameMold { MetalContent: null } && __result) nativeCollections++;
    }

    // Creates an interface test double that delegates calls to the supplied handler.
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handle) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handle;
        return proxy;
    }
    // Exercises mold stacking, casting, persistence, rendering hints and thermal behavior.
    public static void Run()
    {
        // Reports a passing assertion or stops the checks with the supplied failure message.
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
        long elapsed = 0;
        Entity[] nearby = Array.Empty<Entity>();
        var access = Proxy<IBlockAccessor>((method, _) => method.Name == "GetBlockEntity" ? activeFrame : null);
        IWorldAccessor world = Proxy<IWorldAccessor>((method, args) => method.Name switch {
            "get_Side" => EnumAppSide.Server,
            "get_ElapsedMilliseconds" => elapsed,
            "GetEntitiesAround" => nearby,
            "get_Rand" => random,
            "get_Blocks" => blocks.Values.ToArray(),
            "SpawnItemEntity" => RecordDrop((ItemStack)args![0]!),
            "get_BlockAccessor" => access,
            "GetBlock" => args![0] is int id ? blocks.GetValueOrDefault(id) : blocks.Values.FirstOrDefault(b => b.Code.Equals(args[0])),
            "GetItem" => args![0] is int id ? items.FirstOrDefault(i => i.Id == id) : items.FirstOrDefault(i => i.Code.Equals(args[0])),
            _ => null
        });
        // Records an item spawned into the test world.
        object? RecordDrop(ItemStack stack) { dropped.Add(stack); return null; }
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch { "get_World" => world, "get_Side" => EnumAppSide.Server, _ => null });
        foreach (var item in items) item.Attach(api);
        var frame = new BlockEntityMoldFrame { Api = api, Pos = new BlockPos(1, 2, 3) };
        activeFrame = frame;
        foreach (string color in new[] { "blue", "red", "fire", "tan" })
        {
            var block = new TestMold { BlockId = blocks.Count + 1,
                Code = new AssetLocation("paxelvanilla:toolmold-" + color + "-fired-paxel"),
                CollisionBoxes = new[] { new Cuboidf(1f / 16, 0, 1f / 16, 15f / 16, 3f / 16, 15f / 16) },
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
        var castMold = new FrameMold { Mold = frame.Molds[0].Mold.Clone() };
        castMold.Attach(api, frame.Pos);
        castMold.MetalContent = frame.Molds[0].MetalContent.Clone();
        castMold.FillLevel = castMold.Capacity;
        testInventory = Proxy<IPlayerInventoryManager>((_, _) => false);
        var playerType = Assembly.Load("VintagestoryLib").GetType("Vintagestory.Server.ServerPlayer", true)!;
        var caster = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(playerType);
        var logger = Proxy<ILogger>((_, _) => null);
        var compatType = typeof(FrameMold).Assembly.GetType("moldframe.src.compat.ArdynCastingCompatibility", true)!;
        using (var compatibility = (IDisposable)Activator.CreateInstance(compatType, nonPublic: true)!)
        {
            var hook = new Harmony("moldframe.tests.ardyn");
            try
            {
                var nativeTake = AccessTools.Method(typeof(BlockEntityToolMold), "TryTakeContents");
                hook.Patch(AccessTools.PropertyGetter(playerType, nameof(IPlayer.InventoryManager)),
                    prefix: new HarmonyMethod(typeof(MoldFrameChecks), nameof(GetTestInventory)));
                hook.Patch(nativeTake, postfix: new HarmonyMethod(typeof(MoldFrameChecks), nameof(ObserveNativeCollection)));
                AccessTools.Method(compatType, "Install").Invoke(compatibility, new object[] { logger });
                var collect = AccessTools.Method(typeof(FrameMold), "TryCollectWithNativeHooks");
                object[] collector = { caster };
                Check(collect.Invoke(castMold, collector) is true && collect.Invoke(castMold, collector) is false
                    && nativeCollections == 1 && castMold.FillLevel == 0
                    && dropped.Count == 1 && dropped[0].Collectible == head,
                    "the native collection hook sees exactly one successful cast from a single-use frame mold");
                Check(nativeTake.Invoke(new BlockEntityToolMold(), collector) is false,
                    "standalone molds still use the native collection body with the Ardyn bridge active");
            }
            finally
            {
                hook.UnpatchAll(hook.Id);
                testInventory = null;
                dropped.Clear();
            }
        }
        bool wearEnabled = false;
        var modLoader = Proxy<IModLoader>((method, _) => method.Name == "IsModEnabled" && wearEnabled);
        var registry = Proxy<IClassRegistryAPI>((_, args) => (string)args![1]! == "wearandtear:MoldPart"
            ? new TestWearPart((BlockEntity)args[0]!)
            : new TestWearController((BlockEntity)args[0]!));
        var wearApi = Proxy<ICoreAPI>((method, _) => method.Name switch
        {
            "get_ModLoader" => modLoader, "get_ClassRegistry" => registry, "get_Logger" => logger, _ => null
        });
        var wearBlock = new BlockToolMold
        {
            Attributes = new JsonObject(new JObject()),
            BlockEntityBehaviors =
            [
                new() { Name = "wearandtear:PartController" },
                new() { Name = "wearandtear:MoldPart", properties = new JsonObject(JObject.Parse("{Code:'wearandtear:mold'}")) }
            ]
        };
        var wornMold = new FrameMold { Mold = new ItemStack(wearBlock) };
        wornMold.Attach(wearApi, frame.Pos);
        var wearType = typeof(FrameMold).Assembly.GetType("moldframe.src.compat.WearAndTearCompatibility", true)!;
        var applyWear = AccessTools.Method(wearType, "ApplyWear");
        object[] wearArgs = { wornMold, caster };
        const string wearAttribute = "WearAndTear-Durability";
        Check(applyWear.Invoke(null, wearArgs) is false && !wornMold.Mold.Attributes.HasAttribute(wearAttribute),
            "frame molds do not acquire wear attributes when Wear and Tear is disabled");
        wearEnabled = true;
        Check(applyWear.Invoke(null, wearArgs) is false && wornMold.Behaviors.Count == 0
            && wornMold.Mold.Clone().Attributes.GetTreeAttribute(wearAttribute).GetFloat("wearandtear:mold") == 0.5f,
            "native wear is stored on the individual mold item and survives copying without leaving a controller attached");
        Check(applyWear.Invoke(null, wearArgs) is true && wornMold.Behaviors.Count == 0,
            "a worn-out mold requests removal without handing frame destruction to the wear controller");
        amount = 1000;
        frame.ReceiveLiquidMetal(new ItemStack(copper), ref amount, 1100);
        Check(amount == 450 && frame.Molds.All(m => m.FillLevel == 300) && !frame.CanReceiveAny,
            "four molds cap at 1200 units and return unconsumed metal");
        frame.CoolNow(1, null!);
        Check(frame.Molds[3].Temperature == 1080 && frame.Molds[2].Temperature == 1100 && frame.IsHot,
            "weather cooling affects only the topmost mold");
        var entity = new TestEntity();
        typeof(Entity).GetProperty(nameof(Entity.Properties))!.SetValue(entity, new EntityProperties());
        var frameBlock = new BlockMoldFrame { BlockBehaviors = Array.Empty<BlockBehavior>(),
            Code = new AssetLocation("moldframe:moldframe-iron") };
        var selection = new BlockSelection { Position = frame.Pos };
        blocks[10] = new BlockSmeltedContainer { BlockId = 10, Code = new AssetLocation("game:crucible-smelted") };
        var help = frameBlock.GetPlacedBlockInteractionHelp(world, selection, null!);
        var pourHelp = help.Single(h => h.ActionLangCode == "blockhelp-toolmold-pour" && h.HotKeyCode == "shift");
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
        frameBlock.OnEntityCollide(world, entity, frame.Pos, BlockFacing.UP, new Vec3d(), false);
        Check(entity.Damage == 0.5f, "repeated contacts in the same second do not reapply heat damage");
        elapsed += 1000;
        frameBlock.OnEntityCollide(world, entity, frame.Pos, BlockFacing.UP, new Vec3d(), false);
        Check(entity.Damage == 1f, "hot contact can reapply damage after one second");
        frame.Block = frameBlock;
        frameBlock.CollisionBoxes = new[] { new Cuboidf(0.0625f, 0, 0.0625f, 0.9375f, 1, 0.9375f) };
        // Creates a test entity at the supplied coordinates for a heat contact check.
        TestEntity At(double x, double y, double z)
        {
            var visitor = new TestEntity { CollisionBox = new Cuboidf(-0.25f, 0, -0.25f, 0.25f, 1.8f, 0.25f) };
            typeof(Entity).GetProperty(nameof(Entity.Properties))!.SetValue(visitor, new EntityProperties());
            visitor.Pos.X = frame.Pos.X + x;
            visitor.Pos.Y = frame.Pos.Y + y;
            visitor.Pos.Z = frame.Pos.Z + z;
            visitor.Pos.Dimension = frame.Pos.dimension;
            return visitor;
        }
        var touching = new[] { At(-0.1975, 0, 0.5), At(1.1975, 0, 0.5), At(0.5, 0, -0.1975),
            At(0.5, 0, 1.1975), At(0.5, 1.01, 0.5) };
        var outOfReach = At(1.25, 0, 0.5);
        nearby = touching.Append(outOfReach).ToArray();
        var checkContacts = typeof(BlockEntityMoldFrame).GetMethod("CheckHeatContacts", BindingFlags.Instance | BindingFlags.NonPublic)!;
        checkContacts.Invoke(frame, null);
        Check(touching.All(visitor => visitor.Damage == 0.5f) && outOfReach.Damage == 0,
            "heat contact reaches all four sides and the top across a collision margin without reaching distant entities");
        frameBlock.OnEntityCollide(world, touching[^1], frame.Pos, BlockFacing.UP, new Vec3d(), false);
        Check(touching[^1].Damage == 0.5f, "periodic heat checks share the collision damage cooldown");
        frame.CoolNow(25, null!);
        Check(frame.Count == 3 && frame.Molds[2].Temperature == 1100 && dropped.Count == 1
            && dropped[0].Collectible == bits && dropped[0].StackSize >= 41 && dropped[0].StackSize <= 48,
            "thermal shock destroys only the exposed mold and drops the native remaining metal bits");
        Check(addHelp.GetMatchingStacks(addHelp, selection, null!)?.Length == addHelp.Itemstacks.Length,
            "the add-mold interaction returns when a slot becomes available");
        copper.SetTemperature(world, frame.Molds[2].MetalContent, 20);
        elapsed += 1000;
        frameBlock.OnEntityCollide(world, entity, frame.Pos, BlockFacing.UP, new Vec3d(), false);
        Check(frame.ExposedTemperature < 200 && entity.Damage == 1f,
            "a cold top mold shields hotter molds below from weather and contact damage");
        Check(((ITemperatureSensitive)frame).IsHot,
            "a cold top mold does not hide a hot lower mold from the carry heat check");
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
        var moved = (ITreeAttribute)oriented.Clone();
        loaded.SetOrientation(MathF.PI);
        var carryPlacement = typeof(BlockEntityMoldFrame).Assembly.GetType("moldframe.src.compat.CarryOnPlacementCompatibility", true)!;
        var preserveAngle = carryPlacement.GetMethod("PreservePlacementAngle", BindingFlags.Static | BindingFlags.NonPublic)!;
        preserveAngle.Invoke(null, new object[] { loaded, moved, false });
        loaded.FromTreeAttributes(moved, world);
        Check(Math.Abs(loaded.MeshAngle - MathF.PI) < 0.001 && loaded.Count == frame.Count,
            "Carry On restores the mold stack at the new placement angle");
    }

    private sealed class TestWearController(BlockEntity entity) : BlockEntityBehavior(entity)
    {
        public List<TestWearPart> Parts { get; private set; } = null!;
    }

    private sealed class TestWearPart(BlockEntity entity) : BlockEntityBehavior(entity)
    {
        public float Durability { get; set; }

        // Simulates the native damage method without requiring the optional mod assembly.
        public void Damage(IPlayer player)
        {
            if (Blockentity.GetBehavior<TestWearController>()?.Parts.Count != 0)
                throw new InvalidOperationException("The wear controller must not process world parts.");
            Durability -= 0.5f;
        }
    }

    private sealed class FixedRandom : Random
    {
        public double Value = 0.99;
        // Returns a fixed random sample to make the thermal shock result repeatable.
        public override double NextDouble() => Value;
    }
    private sealed class TestMold : BlockToolMold
    {
        // Assigns the fixture API so the test object can use the mock world.
        public void Attach(ICoreAPI core) => api = core;
    }
    private sealed class TestEntity : Entity
    {
        public float Damage;
        public DamageSource? Source;
        // Records the damage delivered to the fixture entity.
        public override bool ReceiveDamage(DamageSource source, float damage) { Source = source; Damage += damage; return true; }
    }
    private sealed class TestMetal : Item
    {
        // Assigns the fixture API so the test object can use the mock world.
        public void Attach(ICoreAPI core) => api = core;
        // Returns the fixture's melting point for casting and cooling checks.
        public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider slots, ItemSlot slot) => 1000;
        // Reads the temperature stored on the fixture stack.
        public override float GetTemperature(IWorldAccessor world, ItemStack stack) => stack.Attributes.GetTreeAttribute("temperature")?.GetFloat("temperature") ?? 20;
        // Writes the fixture stack's temperature for deterministic cooling checks.
        public override void SetTemperature(IWorldAccessor world, ItemStack stack, float temp, bool delayCooldown = true)
            => stack.Attributes.GetOrAddTreeAttribute("temperature").SetFloat("temperature", temp);
    }
}
