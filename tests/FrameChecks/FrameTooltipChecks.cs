using System.Globalization;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;
using moldframe.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

internal static class FrameTooltipChecks
{
    // Creates an interface test double that delegates calls to the supplied handler.
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handle) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>(); ((StubProxy)(object)proxy).Handle = handle; return proxy;
    }

    // Checks item tooltip details, formatting and ordering for packed frame contents.
    public static void Run()
    {
        // Reports a passing assertion or stops the checks with the supplied failure message.
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
        string repo = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(repo, "moldframe/assets"))) repo = Directory.GetParent(repo)!.FullName;
        var blocks = new Dictionary<int, Block>();
        var copper = new TestMetal { ItemId = 1, Code = new AssetLocation("game:ingot-copper"), Variant = new(new Dictionary<string, string> { ["metal"] = "copper" }) };
        var tin = new TestMetal { ItemId = 2, Code = new AssetLocation("game:ingot-tin"), Variant = new(new Dictionary<string, string> { ["metal"] = "tin" }) };
        var items = new[] { copper, tin };
        IWorldAccessor world = null!;
        var access = Proxy<IBlockAccessor>((_, _) => null);
        var loader = Proxy<IModLoader>((_, _) => null);
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch { "get_World" => world, "get_ModLoader" => loader, "get_Side" => EnumAppSide.Server, _ => null });
        world = Proxy<IWorldAccessor>((method, args) => method.Name switch {
            "get_Api" => api, "get_Side" => EnumAppSide.Server, "get_BlockAccessor" => access,
            "GetBlock" => args![0] is int id ? blocks.GetValueOrDefault(id) : blocks.Values.FirstOrDefault(b => b.Code.Equals(args[0])),
            "GetItem" => args![0] is int id ? items.FirstOrDefault(i => i.Id == id) : items.FirstOrDefault(i => i.Code.Equals(args[0])),
            _ => null
        });
        var block = new TestFrame { BlockId = 20, Code = new AssetLocation("moldframe:moldframe-iron"),
            LightHsv = new byte[3], BlockMaterial = EnumBlockMaterial.Metal, CollectibleBehaviors = Array.Empty<CollectibleBehavior>() };
        block.Attach(api); blocks.Add(block.Id, block);
        // Builds a mold fixture with the requested identity, color and casting capacity.
        Block Mold(int id, string domain, string tool, string color, int capacity) => new Vintagestory.GameContent.BlockToolMold {
            CollisionBoxes = new[] { new Cuboidf(1f / 16, 0, 1f / 16, 15f / 16, (tool == "paxel" ? 3f : 2f) / 16, 15f / 16) },
            BlockId = id, Code = new AssetLocation(domain, $"toolmold-{color}-fired-{tool}"),
            Variant = new(new Dictionary<string, string> { ["materialtype"] = "fired", ["tooltype"] = tool, ["color"] = color }),
            Attributes = new JsonObject(JObject.Parse("{requiredUnits:" + capacity + ",fillHeight:" + (capacity == 300 ? 2 : 1) + "}"))
        };
        blocks.Add(1, Mold(1, "paxelvanilla", "paxel", "fire", 300));
        blocks.Add(2, Mold(2, "game", "axe", "blue", 100));
        blocks.Add(3, Mold(3, "game", "shovel", "red", 100));
        var frame = new BlockEntityMoldFrame { Api = api, Pos = new BlockPos(1, 2, 3), Block = block };
        foreach (var moldBlock in blocks.Values.Where(b => b != block))
        {
            var mold = new FrameMold { Mold = new ItemStack(moldBlock) };
            mold.Attach(api, frame.Pos); frame.Molds.Add(mold);
        }
        frame.Molds[1].MetalContent = new ItemStack(copper); frame.Molds[1].FillLevel = 50;
        copper.SetTemperature(world, frame.Molds[1].MetalContent, 900);
        frame.Molds[2].MetalContent = new ItemStack(tin); frame.Molds[2].FillLevel = 100;
        tin.SetTemperature(world, frame.Molds[2].MetalContent, 20);
        // Serializes the test frame into an item stack for tooltip checks.
        ItemStack Pack()
        {
            var stack = new ItemStack(block); var saved = new TreeAttribute(); frame.WriteContents(saved);
            stack.Attributes["moldframeMolds"] = saved; return stack;
        }
        var packed = Pack();
        string before = packed.Attributes.ToJsonToken();
        var empty = new ItemStack(block);
        var entries = new Dictionary<string, string>();
        var service = Proxy<ITranslationService>((method, args) => method.Name switch {
            "HasTranslation" => entries.ContainsKey((string)args![0]!),
            "Get" or "GetMatching" or "GetMatchingIfExists" => string.Format(CultureInfo.InvariantCulture,
                entries.GetValueOrDefault((string)args![0]!, (string)args[0]!), (object[])args[1]!),
            _ => null
        });
        string previous = Lang.CurrentLocale;
        const string locale = "paxel-frame-tooltip-tests";
        bool addedEnglishFallback = !Lang.AvailableLanguages.ContainsKey("en");
        if (addedEnglishFallback) Lang.AvailableLanguages.Add("en", service);
        Lang.AvailableLanguages.Add(locale, service); Lang.ChangeLanguage(locale);
        // Captures the held-item tooltip for the supplied stack.
        string Render(ItemStack stack, bool debug = false)
        {
            var text = new StringBuilder(); block.GetHeldItemInfo(new DummySlot(stack), text, world, debug); return text.ToString();
        }
        // Builds the expected tooltip header for the given number of molds.
        string Header(int count) => string.Format(CultureInfo.InvariantCulture, entries["moldframe:moldframe-item-contents"], count);
        try
        {
            foreach (string file in Directory.GetFiles(Path.Combine(repo, "moldframe/assets/moldframe/lang"), "*.json"))
            {
                entries = JObject.Parse(File.ReadAllText(file)).Properties().ToDictionary(p => p.Name, p => (string)p.Value!);
                entries["metalmold-blockinfo-unitsofmetal"] = "{0}/{4} units of {1} {2} ({3})";
                entries["metalmold-blockinfo-emptymold"] = "0/{0} units of metal";
                entries["liquid"] = "liquid"; entries["soft"] = "soft"; entries["hardened"] = "hardened";
                entries["material-copper"] = "Copper"; entries["material-tin"] = "Tin"; entries["Cold"] = "Cold";
                entries["{0}°C"] = "{0}°C"; entries["Material: "] = "Material: "; entries["blockmaterial-Metal"] = "Metal";
                entries["game:block-toolmold-blue-fired-axe"] = "Blue axe mold";
                entries["game:block-toolmold-red-fired-shovel"] = "Red shovel mold";
                string text = Render(packed);
                Check(text.Contains(Header(3)) && text.Contains("0/300 units of metal")
                    && text.Contains("50/100 units of liquid Copper (900°C)") && text.Contains("100/100 units of hardened Tin (Cold)")
                    && text.Contains(frame.Molds[0].Mold.GetName()) && text.Contains("Blue axe mold") && text.Contains("Red shovel mold")
                    && text.Contains("Material: Metal"),
                    Path.GetFileNameWithoutExtension(file) + ": packed-frame tooltip includes localized contents, individual mold names, native base info, fills, metals, states, and temperatures");
            }
            Check(before == packed.Attributes.ToJsonToken(), "tooltip reads and temperature calculations cannot mutate stored frame contents");
            Check(Render(empty).Contains(Header(0)) && !Render(empty).Contains("50/100")
                && Render(packed).Contains(Header(3)), "shared frame definitions keep empty and filled item tooltips independent");
            Check(Render(packed, true).Contains(Header(3)), "debug item tooltips preserve the packed contents list");
            var restored = new BlockEntityMoldFrame { Api = api, Pos = frame.Pos, Block = block };
            restored.ReadContents((ITreeAttribute)packed.Attributes["moldframeMolds"], world);
            Check(restored.Count == 3 && restored.Molds[1].FillLevel == 50 && restored.Molds[2].FillLevel == 100,
                "reading the item tooltip leaves the frame ready to restore its original casting state");
            frame.Molds.Clear();
            for (int i = 0; i < 6; i++) { var mold = new FrameMold { Mold = new ItemStack(blocks[2]) }; mold.Attach(api, frame.Pos); frame.Molds.Add(mold); }
            string six = Render(Pack());
            Check(six.Contains(Header(6)) && six.Split("0/100 units of metal").Length == 7,
                "packed-frame tooltips include all six native mold slots");
            var invalid = new ItemStack(block); var bad = new TreeAttribute(); bad.SetInt("count", 6);
            bad["mold0"] = new TreeAttribute(); invalid.Attributes["moldframeMolds"] = bad;
            Check(Render(invalid).Contains(Header(0)), "incomplete saved entries are ignored safely when displaying contents");
        }
        finally
        {
            Lang.ChangeLanguage(previous); Lang.AvailableLanguages.Remove(locale);
            if (addedEnglishFallback) Lang.AvailableLanguages.Remove("en");
        }
    }

    private sealed class TestFrame : BlockMoldFrame { 
        // Assigns the fixture API so the test object can use the mock world.
        public void Attach(ICoreAPI core) => api = core;
     }
    private sealed class TestMetal : Item
    {
        // Returns the fixture's melting point for casting and cooling checks.
        public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider slots, ItemSlot slot) => 1000;
        // Reads the temperature stored on the fixture stack.
        public override float GetTemperature(IWorldAccessor world, ItemStack stack)
        {
            stack.Attributes.SetInt("tooltipReads", stack.Attributes.GetInt("tooltipReads") + 1);
            return stack.Attributes.GetFloat("testTemperature", 20);
        }
        // Writes the fixture stack's temperature for deterministic cooling checks.
        public override void SetTemperature(IWorldAccessor world, ItemStack stack, float temperature, bool delayCooldown = true)
            => stack.Attributes.SetFloat("testTemperature", temperature);
    }
}
