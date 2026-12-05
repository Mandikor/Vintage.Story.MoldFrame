using System.Reflection;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

internal static class MixedMoldChecks
{
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handler;
        return proxy;
    }

    public static void Run()
    {
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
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
            "GetBlock" => args![0] is int id ? blocks.GetValueOrDefault(id) : blocks.Values.FirstOrDefault(b => b.Code.Equals(args[0])),
            "GetItem" => args![0] is int id ? items.GetValueOrDefault(id) : items.Values.FirstOrDefault(i => i.Code.Equals(args[0])),
            _ => null
        });
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch { "get_Side" => side, "get_World" => world, _ => null });
        var blockFrame = new BlockMoldFrame { Code = new AssetLocation("paxelvanilla:moldframe-iron") };
        frame = new BlockEntityMoldFrame { Api = api, Pos = new BlockPos(1, 2, 3), Block = blockFrame };
        string nativePath = Path.Combine(Environment.GetEnvironmentVariable("VINTAGE_STORY")!, "assets/survival/blocktypes/clay/fired/toolmold.json");
        var definition = JObject.Parse(File.ReadAllText(nativePath));
        var solve = Assembly.Load("VSEssentials").GetType("Vintagestory.ServerMods.NoObf.RegistryObjectType")!
            .GetMethod("solveByType", BindingFlags.Static | BindingFlags.NonPublic)!;
        TestMold Native(string tool, string color = "blue")
        {
            var variants = new Vintagestory.API.Datastructures.OrderedDictionary<string, string> { ["color"] = color, ["materialtype"] = "fired", ["tooltype"] = tool };
            var resolved = (JObject)definition.DeepClone();
            string code = $"toolmold-{color}-fired-{tool}";
            solve.Invoke(null, new object[] { resolved, code, variants });
            resolved = JObject.Parse(variants.Aggregate(resolved.ToString(), (json, pair) => json.Replace("{" + pair.Key + "}", pair.Value)));
            var block = new TestMold { BlockId = blocks.Count + 1, Code = new AssetLocation("game", code), Variant = new(variants.ToDictionary(p => p.Key, p => p.Value)),
                Attributes = new JsonObject(resolved["attributes"]!),
                Shape = resolved.GetValue("shape", StringComparison.OrdinalIgnoreCase)!.ToObject<CompositeShape>()! };
            block.Attach(api); blocks.Add(block.Id, block);
            return block;
        }
        var native = new[] { "axe", "pickaxe", "shovel", "blade-falx", "hammer", "hoe", "prospectingpick", "lamellae" }
            .ToDictionary(t => t, t => Native(t));
        var paxel = new TestMold { BlockId = blocks.Count + 1, Code = new AssetLocation("paxelvanilla:toolmold-fire-fired-paxel"),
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
        bool Insert(Block block) { slot.Itemstack = new ItemStack(block); return frame.TryInsertMold(slot); }

        Check(native.Values.All(b => BlockEntityMoldFrame.MoldHeight(b) == 2), "all eight native flat tool mold types are accepted as two-voxel molds");
        foreach (string tool in new[] { "helvehammer", "anvil" })
        {
            var excluded = Native(tool);
            Check(!Insert(excluded) && !slot.Empty && BlockEntityMoldFrame.MoldHeight(excluded) == 0,
                tool + ": excluded molds are rejected without consuming the held item");
        }
        var ingot = new BlockIngotMold { BlockId = blocks.Count + 1, Code = new AssetLocation("game:ingotmold-blue-fired") };
        Check(!Insert(ingot) && !slot.Empty, "ingot molds cannot be inserted or consumed");
        Check(BlockEntityMoldFrame.MoldHeight(new BlockToolMold { Code = new AssetLocation("game:toolmold-blue-raw-axe"),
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

    private sealed class TestMold : BlockToolMold { public void Attach(ICoreAPI core) => api = core; }
    private sealed class TestMetal : Item
    {
        public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider slots, ItemSlot slot) => 1000;
        public override float GetTemperature(IWorldAccessor world, ItemStack stack) => stack.Attributes.GetFloat("testTemperature", 20);
        public override void SetTemperature(IWorldAccessor world, ItemStack stack, float temperature, bool delayCooldown = true)
            => stack.Attributes.SetFloat("testTemperature", temperature);
    }
}
