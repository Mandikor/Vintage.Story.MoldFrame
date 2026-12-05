using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using moldframe.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

internal static class MixedMoldChecks
{
    // Creates an interface test double that delegates calls to the supplied handler.
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handler;
        return proxy;
    }

    // Checks size limits, mixed mold stacks, upper cells and targeted pouring.
    public static void Run()
    {
        // Reports a passing assertion or stops the checks with the supplied failure message.
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
        var xl = new BlockMoldFrame {
            Variant = new(new Dictionary<string, string> { ["size"] = "xl" }),
            CollisionBoxes = new[] { new Cuboidf(0.04f, 0, 0.04f, 0.96f, 2.345f, 0.96f) }
        };
        var xlPos = new BlockPos(1, 2, 3);
        var topPos = xlPos.UpCopy(2);
        var cap = new BlockMoldFrameCollisionTop();
        Block baseBlock = xl;
        var collisionAccess = Proxy<IBlockAccessor>((method, args) =>
            method.Name == "GetBlock" && xlPos.Equals(args![0]) ? baseBlock : null);
        var capBox = cap.GetCollisionBoxes(collisionAccess, topPos).Single();
        Check(capBox.Y1 == 0 && Math.Abs(topPos.Y + capBox.Y2 - (xlPos.Y + 2.345f)) < 0.0001f
            && capBox.X1 == xl.CollisionBoxes[0].X1 && capBox.Z2 == xl.CollisionBoxes[0].Z2,
            "the third-cell collision box covers the top of the XL frame at its configured world height");
        baseBlock = new Block();
        Check(cap.GetCollisionBoxes(collisionAccess, topPos).Length == 0
            && cap.GetSelectionBoxes(collisionAccess, topPos).Length == 0,
            "the XL collision helper is pass-through without its frame and does not intercept targeting");
        var middle = new BlockMoldFrameCollisionTop { Attributes = new JsonObject(JObject.Parse("{frameOffset:1}")) };
        var upperFrame = new BlockEntityMoldFrame { Block = xl, Pos = xlPos };
        var flatMold = new BlockToolMold { Code = new AssetLocation("game:toolmold-blue-fired-axe"),
            CollisionBoxes = new[] { new Cuboidf(1f / 16, 0, 1f / 16, 15f / 16, 2f / 16, 15f / 16) },
            Variant = new(new Dictionary<string, string> { ["materialtype"] = "fired", ["tooltype"] = "axe" }) };
        for (int i = 0; i < 18; i++) upperFrame.Molds.Add(new FrameMold { Mold = new ItemStack(flatMold) });
        var air = new Block();
        // Returns the fixture block at the requested world position.
        Block BlockAt(BlockPos pos) => pos.Equals(xlPos) ? xl : pos.Equals(topPos) ? cap
            : pos.Equals(xlPos.UpCopy()) ? middle : air;
        var selectionAccess = Proxy<IBlockAccessor>((method, args) => method.Name switch {
            "GetBlock" => BlockAt((BlockPos)args![0]!),
            "GetBlockEntity" => upperFrame,
            _ => null
        });
        var supplier = Proxy<IWorldIntersectionSupplier>((method, args) => method.Name switch {
            "get_blockAccessor" => selectionAccess,
            "GetBlock" => BlockAt((BlockPos)args![0]!),
            "GetBlockIntersectionBoxes" => BlockAt((BlockPos)args![0]!).GetSelectionBoxes(selectionAccess, (BlockPos)args[0]!),
            _ => null
        });
        var harmony = new Harmony("moldframe.tests.upper-selection");
        harmony.CreateClassProcessor(typeof(BlockMoldFrameCollisionTop)).Patch();
        try
        {
            var ray = new AABBIntersectionTest(supplier);
            foreach (var (height, moldIndex) in new[] { (3.1, 8), (4.04, 15) })
            {
                var hit = ray.GetSelectedBlock(new Vec3d(0.5, height, 3.5), new Vec3d(1.8, height, 3.5));
                Check(hit != null && hit.Block == xl && upperFrame.SelectedMoldIndex(hit) == moldIndex
                    && Math.Abs(hit.HitPosition.Y - (height - xlPos.Y)) < 0.0001,
                    "a horizontal ray into an upper cell selects the original mold index at frame-relative height");
            }
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
        var blocks = new Dictionary<int, Block>();
        var items = new Dictionary<int, Item>();
        var copper = new TestMetal { ItemId = 1, Code = new AssetLocation("game:ingot-copper") };
        var tin = new TestMetal { ItemId = 2, Code = new AssetLocation("game:ingot-tin") };
        items.Add(1, copper); items.Add(2, tin);
        BlockEntityMoldFrame frame = null!;
        EnumAppSide side = EnumAppSide.Server;
        var access = Proxy<IBlockAccessor>((method, _) => method.Name == "GetBlockEntity" ? frame : null);
        var world = Proxy<IWorldAccessor>((method, args) => method.Name switch {
            "get_Side" => side, "get_BlockAccessor" => access, "get_Blocks" => blocks.Values.ToArray(),
            "RegisterCallback" => 1L,
            "GetBlock" => args![0] is int id ? blocks.GetValueOrDefault(id) : blocks.Values.FirstOrDefault(b => b.Code.Equals(args[0])),
            "GetItem" => args![0] is int id ? items.GetValueOrDefault(id) : items.Values.FirstOrDefault(i => i.Code.Equals(args[0])),
            _ => null
        });
        var assets = Proxy<IAssetManager>((method, args) => method.Name == "TryGet" ? Proxy<IAsset>((read, _) =>
            read.Name == "ToObject" ? Newtonsoft.Json.JsonConvert.DeserializeObject<Shape>(
                ((AssetLocation)args![0]!).Path.Contains("oversized")
                    ? """{"elements":[{"from":[0,0,0],"to":[16,3,16],"faces":{"up":{"texture":"#floor"}}}]}"""
                    : """{"elements":[{"from":[3,0,3],"to":[13,1,13],"faces":{"up":{"texture":"#floor"}},"children":[{"from":[-2,0,-2],"to":[0,3,12],"faces":{"west":{"texture":"#other"}}}]}]}""")
                : null) : null);
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch {
            "get_Side" => side, "get_World" => world, "get_Assets" => assets, _ => null
        });
        copper.Attach(api);
        var blockFrame = new BlockMoldFrame { Code = new AssetLocation("moldframe:moldframe-iron") };
        frame = new BlockEntityMoldFrame { Api = api, Pos = new BlockPos(1, 2, 3), Block = blockFrame };
        string nativePath = Path.Combine(Environment.GetEnvironmentVariable("VINTAGE_STORY")!, "assets/survival/blocktypes/clay/fired/toolmold.json");
        var definition = JObject.Parse(File.ReadAllText(nativePath));
        var solve = Assembly.Load("VSEssentials").GetType("Vintagestory.ServerMods.NoObf.RegistryObjectType")!
            .GetMethod("solveByType", BindingFlags.Static | BindingFlags.NonPublic)!;
        // Creates a vanilla-style tool mold for the requested tool and color.
        TestMold Native(string tool, string color = "blue")
        {
            var variants = new Vintagestory.API.Datastructures.OrderedDictionary<string, string> { ["color"] = color, ["materialtype"] = "fired", ["tooltype"] = tool };
            var resolved = (JObject)definition.DeepClone();
            string code = $"toolmold-{color}-fired-{tool}";
            solve.Invoke(null, new object[] { resolved, code, variants });
            resolved = JObject.Parse(variants.Aggregate(resolved.ToString(), (json, pair) => json.Replace("{" + pair.Key + "}", pair.Value)));
            var block = new TestMold { BlockId = blocks.Count + 1, Code = new AssetLocation("game", code), Variant = new(variants.ToDictionary(p => p.Key, p => p.Value)),
                Attributes = new JsonObject(resolved["attributes"]!),
                CollisionBoxes = new[] { resolved.GetValue("collisionbox", StringComparison.OrdinalIgnoreCase)!.ToObject<Cuboidf>()! },
                Shape = resolved.GetValue("shape", StringComparison.OrdinalIgnoreCase)!.ToObject<CompositeShape>()! };
            block.Attach(api); blocks.Add(block.Id, block);
            return block;
        }
        var native = new[] { "axe", "pickaxe", "shovel", "blade-falx", "hammer", "hoe", "prospectingpick", "lamellae" }
            .ToDictionary(t => t, t => Native(t));
        var paxel = new TestMold { BlockId = blocks.Count + 1, Code = new AssetLocation("paxelvanilla:toolmold-fire-fired-paxel"),
            CollisionBoxes = new[] { new Cuboidf(1f / 16, 0, 1f / 16, 15f / 16, 3f / 16, 15f / 16) },
            Variant = new(new Dictionary<string, string> { ["materialtype"] = "fired", ["tooltype"] = "paxel", ["color"] = "fire" }),
            Attributes = new JsonObject(JObject.Parse("{requiredUnits:300,fillHeight:2,drop:{type:'item',code:'paxelvanilla:paxelhead-{metal}'}}")) };
        paxel.Attach(api); blocks.Add(paxel.Id, paxel);
        foreach (var pair in native)
        {
            string drop = pair.Key switch { "blade-falx" => "bladehead-falx", "lamellae" => "metallamellae", _ => pair.Key + "head" };
            var item = new TestMetal { ItemId = items.Count + 1, Code = new AssetLocation("game", drop + "-copper") };
            items.Add(item.Id, item);
        }
        var paxelHead = new TestMetal { ItemId = items.Count + 1, Code = new AssetLocation("paxelvanilla:paxelhead-copper") };
        items.Add(paxelHead.Id, paxelHead);
        var inventory = new InventoryGeneric(1, null!, null!) { Api = api };
        var slot = inventory[0];
        // Puts the supplied mold into the frame through an inventory slot.
        bool Insert(Block block) { slot.Itemstack = new ItemStack(block); return frame.TryInsertMold(slot); }

        Check(native.Values.All(b => BlockEntityMoldFrame.MoldHeight(b) == 2), "all eight native flat tool mold types are accepted as two-voxel molds");
        var modded = Native("axe");
        modded.Code = new AssetLocation("example:custom-tool-mold");
        modded.Variant = new(new Dictionary<string, string>());
        Check(Insert(modded) && frame.UsedHeight == 2 && frame.TryRemoveMold(0, out var removedModded)
            && removedModded?.Block == modded, "a standard sized third-party tool mold fits without a vanilla name or material variant");
        foreach (string key in new[] { "materialtype", "type" })
        {
            foreach (string state in new[] { "fired", "burned" })
            {
                modded.Variant = new(new Dictionary<string, string> { [key] = state });
                Check(Insert(modded) && frame.TryRemoveMold(0, out _), $"a standard sized third-party mold accepts {key}={state}");
            }
            modded.Variant = new(new Dictionary<string, string> { [key] = "raw" });
            Check(!Insert(modded) && !slot.Empty, $"a mold with {key}=raw is rejected without consuming it");
        }
        modded.Variant = new(new Dictionary<string, string> { ["type"] = "burned" });
        Cuboidf box = modded.CollisionBoxes[0];
        box.Y2 = 10f / 16;
        blockFrame.Variant = new(new Dictionary<string, string> { ["size"] = "s" });
        Check(!Insert(modded) && !slot.Empty, "a ten-voxel mold does not fit the six-voxel S frame");
        blockFrame.Variant = new(new Dictionary<string, string> { ["size"] = "m" });
        Check(Insert(native["axe"]) && Insert(modded) && frame.UsedHeight == 12 && !frame.CanInsert(native["hoe"]),
            "a ten-voxel mold and a flat mold fill the M frame");
        var tallStack = new TreeAttribute();
        frame.WriteContents(tallStack);
        frame.ReadContents(tallStack, world);
        Check(frame.Count == 2 && frame.Molds[1].Mold.Block == modded
            && Math.Abs(frame.MoldOffset(1) - (BlockEntityMoldFrame.StackBase + 2)) < 0.001f
            && frame.TryRemoveMold(0, out _) && Math.Abs(frame.MoldOffset(0) - BlockEntityMoldFrame.StackBase) < 0.001f,
            "a tall mold survives save/load and slides down when the lower mold is removed");
        frame.Molds.Clear();
        box.Y2 = 10.5f / 16;
        Check(BlockEntityMoldFrame.MoldHeight(modded) == 11 && Insert(modded) && !frame.CanInsert(native["axe"]),
            "fractional mold heights reserve the next whole voxel");
        frame.Molds.Clear();
        box.Y2 = 1f / 16;
        for (int i = 0; i < 12; i++) Insert(modded);
        frame.WriteContents(tallStack);
        frame.ReadContents(tallStack, world);
        Check(frame.Count == 12 && frame.UsedHeight == 12, "one-voxel molds survive save/load beyond the old six-slot limit");
        frame.Molds.Clear();
        blocks.Remove(modded.Id);
        var fullBoxMold = Native("axe");
        fullBoxMold.Code = new AssetLocation("example:toolmold-burned-axe");
        fullBoxMold.Variant = new(new Dictionary<string, string> { ["type"] = "burned" });
        fullBoxMold.Shape = new CompositeShape { Base = new AssetLocation("example:compatible"), rotateY = 90 };
        fullBoxMold.CollisionBoxes = new[] { new Cuboidf(0, 0, 0, 1, 3f / 16, 1) };
        Check(Insert(fullBoxMold) && frame.UsedHeight == 3,
            "a burned mold with a full-block hitbox fits based on its nested model geometry");
        frame.WriteContents(tallStack);
        frame.ReadContents(tallStack, world);
        Check(frame.Count == 1 && frame.UsedHeight == 3 && frame.TryRemoveMold(0, out var recovered)
            && recovered?.Block == fullBoxMold, "a shape-validated mold survives save/load and can be removed");
        blocks.Remove(fullBoxMold.Id);
        var oversized = Native("axe");
        oversized.Variant = new(new Dictionary<string, string> { ["materialtype"] = "burned" });
        oversized.CollisionBoxes = fullBoxMold.CollisionBoxes;
        oversized.Shape = new CompositeShape { Base = new AssetLocation("example:oversized") };
        Check(!Insert(oversized) && !slot.Empty, "a truly oversized model is rejected even with the same hitbox and burned state");
        blocks.Remove(oversized.Id);
        foreach (string tool in new[] { "helvehammer", "anvil" })
        {
            var excluded = Native(tool);
            Check(!Insert(excluded) && !slot.Empty && BlockEntityMoldFrame.MoldHeight(excluded) == 0,
                tool + ": excluded molds are rejected without consuming the held item");
        }
        var ingot = new BlockIngotMold { BlockId = blocks.Count + 1, Code = new AssetLocation("game:ingotmold-blue-fired") };
        Check(!Insert(ingot) && !slot.Empty, "ingot molds cannot be inserted or consumed");
        Check(BlockEntityMoldFrame.MoldHeight(new BlockToolMold { Code = new AssetLocation("game:toolmold-blue-raw-axe"),
            CollisionBoxes = flatMold.CollisionBoxes,
            Variant = new(new Dictionary<string, string> { ["materialtype"] = "raw", ["tooltype"] = "axe" }) }) == 0,
            "unfired native forms remain unsupported");
        for (int i = 0; i < 6; i++) Check(Insert(native["axe"]), "native flat mold " + (i + 1) + " fits the frame");
        Check(frame.Count == 6 && frame.UsedHeight == 12 && !Insert(native["hammer"]) && !Insert(paxel),
            "six native molds fill twelve voxels and reject any additional mold");
        frame.Molds.Clear();
        Check(Insert(paxel) && Insert(native["axe"]) && Insert(paxel) && Insert(native["shovel"]) && Insert(native["hammer"])
            && frame.Count == 5 && frame.UsedHeight == 12, "two Paxel and three native molds share a full mixed stack");
        Check(frame.Molds.Select((_, i) => frame.MoldOffset(i)).Zip(new[] { 1.3f, 4.3f, 6.3f, 9.3f, 11.3f }).All(v => Math.Abs(v.First - v.Second) < 0.001),
            "mixed stack offsets use cumulative physical heights");
        var boxes = blockFrame.GetSelectionBoxes(access, frame.Pos);
        Check(boxes.Length == 6 && Math.Abs(boxes[2].Y1 * 16 - 4.3) < 0.001 && Math.Abs(boxes[2].Y2 * 16 - 6.3) < 0.001
            && Math.Abs(boxes[^1].Y2 * 16 - 13.3) < 0.001, "selection outlines match each mixed mold's actual height and position");
        Check(frame.TryRemoveMold(1, out var removed) && removed!.Block == native["axe"] && frame.UsedHeight == 10
            && Math.Abs(frame.MoldOffset(1) - 4.3) < 0.001, "removing a middle native mold compacts all forms above it by two voxels");
        Check(!frame.CanInsert(paxel) && frame.CanInsert(native["axe"]), "two free voxels accept a native mold but not a Paxel mold");
        var hint = blockFrame.GetPlacedBlockInteractionHelp(world, new BlockSelection { Position = frame.Pos }, null!)[0];
        var matches = hint.GetMatchingStacks(hint, new BlockSelection { Position = frame.Pos }, null!);
        Check(matches!.Length == 8 && matches.All(s => s.Block.Code.Domain == "game"), "insertion hints show only allowed forms that fit the remaining height");
        frame.Molds.Clear();
        Insert(paxel); Insert(native["axe"]); Insert(native["shovel"]);
        var caster = new EntityPlayer { World = world, Api = api };
        caster.Controls.ShiftKey = true;
        var target = new BlockSelection { Position = frame.Pos, SelectionBoxIndex = 2 };
        var smeltedContainer = new TestCrucible();
        var crucible = new DummySlot(new ItemStack(smeltedContainer));
        smeltedContainer.SetContents(crucible.Itemstack, new ItemStack(copper), 150);
        Type pouring = typeof(BlockEntityMoldFrame).Assembly.GetType("moldframe.src.compat.FramePourInteraction", true)!;
        var interactionHarmony = new Harmony("moldframe.tests.targeted-pour");
        interactionHarmony.CreateClassProcessor(pouring).Patch();
        try
        {
            var handling = EnumHandHandling.NotHandled;
            smeltedContainer.OnHeldInteractStart(crucible, caster, target, null!, true, ref handling);
            Check(handling == EnumHandHandling.PreventDefault, "a targeted pour starts through the native crucible entry point");
            caster.Controls.ShiftKey = false;
            target.SelectionBoxIndex = 3;
            for (int i = 0; i < 50; i++)
                if (!smeltedContainer.OnHeldInteractStep(1f, crucible, caster, target, null!))
                    throw new Exception($"The native crucible stopped on step {i + 1} with fill {frame.Molds[1].FillLevel}");
            Check(!smeltedContainer.OnHeldInteractStep(1f, crucible, caster, target, null!)
                && crucible.Itemstack?.Attributes.GetInt("units") == 50
                && frame.Molds.Select(m => m.FillLevel).SequenceEqual(new[] { 0, 100, 0 }),
                "the native crucible keeps the starting mold despite later input changes and stops with excess metal intact");
            Check(frame.CanReceiveAny, "the targeted restriction does not affect the other molds after the pour");
        }
        finally
        {
            interactionHarmony.UnpatchAll(interactionHarmony.Id);
        }
        frame.Molds.Clear();
        Insert(paxel); Insert(native["axe"]); Insert(native["shovel"]);
        int amount = 450;
        frame.ReceiveLiquidMetal(new ItemStack(copper), ref amount, 1100);
        Check(amount == 0 && frame.Molds.Select(m => m.FillLevel).SequenceEqual(new[] { 300, 100, 50 })
            && frame.Molds.Select(m => m.Capacity).SequenceEqual(new[] { 300, 100, 100 }),
            "native and Paxel capacities fill bottom-up without losing or duplicating metal");
        Check(!frame.Molds[2].CanReceive(new ItemStack(tin)), "partially filled native molds reject a different metal");
        foreach (var mold in frame.Molds.Take(2)) copper.SetTemperature(world, mold.MetalContent, 20);
        Check(frame.Molds[0].GetStateAwareMoldedStacks().Single().Collectible == paxelHead
            && frame.Molds[1].GetStateAwareMoldedStacks().Single().Collectible.Code.Equals(new AssetLocation("game:axehead-copper")),
            "mixed forms resolve their own correct native or Paxel casting output");
        var renderers = (List<ToolMoldRenderer>)typeof(BlockEntityMoldFrame).GetField("renderers", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(frame)!;
        foreach (var mold in frame.Molds) renderers.Add((ToolMoldRenderer)RuntimeHelpers.GetUninitializedObject(typeof(ToolMoldRenderer)));
        typeof(BlockEntityMoldFrame).GetMethod("UpdateRenderers", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(frame, null);
        Check(Math.Abs(renderers[0].Level + 0.6766667f - 4.2f) < 0.001
            && Math.Abs(renderers[1].Level + 0.6766667f - 6.2f) < 0.001
            && Math.Abs(renderers[2].Level + 0.6766667f - 7.7f) < 0.001,
            "mixed metal surfaces follow cumulative mold positions and full surfaces remain 0.1 voxel below each rim");
        renderers.Clear();
        var saved = new TreeAttribute(); frame.WriteContents(saved);
        var restored = new BlockEntityMoldFrame { Api = api, Pos = frame.Pos, Block = blockFrame };
        restored.ReadContents(saved, world);
        Check(restored.Count == 3 && restored.UsedHeight == 7 && restored.Molds.Select(m => m.FillLevel).SequenceEqual(new[] { 300, 100, 50 })
            && restored.Molds[2].Temperature == 1100 && restored.Molds[0].Mold.Block == paxel,
            "mixed save/load retains types, colors, individual fills, and temperatures");
        frame.Molds.Clear();
        for (int i = 0; i < 6; i++) Insert(native["axe"]);
        frame.WriteContents(saved); restored.ReadContents(saved, world);
        Check(restored.Count == 6 && restored.UsedHeight == 12, "all six native molds survive save/load without four-slot truncation");
        frame.Molds.Clear();
        for (int i = 0; i < 4; i++) Insert(paxel);
        Check(frame.Count == 4 && !frame.CanInsert(paxel) && !frame.CanInsert(native["axe"]), "four Paxel molds still fill the frame exactly");
        side = EnumAppSide.Client; frame.Molds.Clear();
        Check(!Insert(native["axe"]) && frame.Count == 0 && !slot.Empty, "client insertion does not mutate inventory or authoritative mold state");
    }

    private sealed class TestMold : BlockToolMold { 
        // Assigns the fixture API so the test object can use the mock world.
        public void Attach(ICoreAPI core) => api = core;
     }
    private sealed class TestCrucible : BlockSmeltedContainer
    {
        // Returns a fixed hot temperature for the test block.
        public override float GetTemperature(IWorldAccessor world, ItemStack stack) => 1100;
    }
    private sealed class TestMetal : Item
    {
        // Assigns the fixture API so the test object can use the mock world.
        public void Attach(ICoreAPI core) => api = core;
        // Returns the fixture's melting point for casting and cooling checks.
        public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider slots, ItemSlot slot) => 1000;
        // Reads the temperature stored on the fixture stack.
        public override float GetTemperature(IWorldAccessor world, ItemStack stack)
            => stack.Attributes.GetTreeAttribute("temperature")?.GetFloat("temperature") ?? 20;
        // Writes the fixture stack's temperature for deterministic cooling checks.
        public override void SetTemperature(IWorldAccessor world, ItemStack stack, float temperature, bool delayCooldown = true)
            => stack.Attributes.GetOrAddTreeAttribute("temperature").SetFloat("temperature", temperature);
    }
}
