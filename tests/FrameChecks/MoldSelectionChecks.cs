using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json.Linq;
using moldframe.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

internal static class MoldSelectionChecks
{
    // Creates an interface test double that delegates calls to the supplied handler.
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handler;
        return proxy;
    }

    // Checks mold selection, inspection feedback and the conditions for collecting a cast.
    public static void Run()
    {
        // Reports a passing assertion or stops the checks with the supplied failure message.
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS: " + message); }
        string repo = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(repo, "moldframe/assets")))
            repo = Directory.GetParent(repo)?.FullName ?? throw new Exception("Repository not found");
        BlockEntityMoldFrame frame = null!;
        var access = Proxy<IBlockAccessor>((method, _) => method.Name == "GetBlockEntity" ? frame : null);
        var world = Proxy<IWorldAccessor>((method, _) => method.Name switch {
            "get_BlockAccessor" => access, "get_Side" => EnumAppSide.Server, _ => null
        });
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch {
            "get_World" => world, "get_Side" => EnumAppSide.Server, _ => null
        });
        var block = new BlockMoldFrame { Code = new AssetLocation("moldframe:moldframe-iron") };
        frame = new BlockEntityMoldFrame { Api = api, Pos = new BlockPos(1, 2, 3), Block = block };
        var metal = new TestMetal { ItemId = 1, Code = new AssetLocation("game:ingot-copper"),
            Variant = new(new Dictionary<string, string> { ["metal"] = "copper" }) };
        string[] colors = { "blue", "red", "fire", "tan" };
        for (int i = 0; i < colors.Length; i++)
        {
            var mold = new FrameMold { Mold = new ItemStack(new BlockToolMold {
                BlockId = i + 1, Code = new AssetLocation("paxelvanilla", "toolmold-" + colors[i] + "-fired-paxel"),
                CollisionBoxes = new[] { new Cuboidf(1f / 16, 0, 1f / 16, 15f / 16, 3f / 16, 15f / 16) },
                Attributes = new Vintagestory.API.Datastructures.JsonObject(JObject.Parse("{requiredUnits:300,fillHeight:2}"))
            }) };
            mold.Attach(api, frame.Pos);
            if (i > 0)
            {
                mold.MetalContent = new ItemStack(metal);
                mold.FillLevel = i == 1 ? 150 : 300;
                metal.SetTemperature(world, mold.MetalContent, i == 1 ? 900 : i == 2 ? 500 : 20);
            }
            frame.Molds.Add(mold);
        }

        // IPlayer has internal members and cannot be a DispatchProxy. Use only the native selection getter.
        Type playerType = Type.GetType("Vintagestory.Server.ServerPlayer, VintagestoryLib", true)!;
        var player = (IPlayer)RuntimeHelpers.GetUninitializedObject(playerType);
        var dataField = playerType.GetField("worlddata", BindingFlags.NonPublic | BindingFlags.Instance)!;
        object data = RuntimeHelpers.GetUninitializedObject(dataField.FieldType);
        var entity = new EntityPlayer();
        dataField.FieldType.GetProperty("EntityPlayer")!.SetValue(data, entity);
        dataField.SetValue(player, data);
        var selection = new BlockSelection { Position = frame.Pos.Copy() };
        entity.BlockSelection = selection;

        var entries = new Dictionary<string, string>();
        var translation = Proxy<ITranslationService>((method, args) => method.Name switch {
            "HasTranslation" => true,
            "Get" or "GetMatching" or "GetMatchingIfExists" => string.Format(CultureInfo.InvariantCulture,
                entries.GetValueOrDefault((string)args![0]!, (string)args[0]!), (object[])args[1]!),
            _ => null
        });
        string previousLocale = Lang.CurrentLocale;
        const string testLocale = "paxel-mold-selection-tests";
        Lang.AvailableLanguages.Add(testLocale, translation);
        Lang.ChangeLanguage(testLocale);
        try
        {
            // Calls the named frame validation method for the selected test mold.
            string? Error(string method, int index) => (string?)typeof(BlockEntityMoldFrame)
                .GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { frame.Molds[index] });
            Check(Error("RemovalError", 0) == null && Error("RemovalError", 1) == "metal"
                && Error("RemovalError", 3) == "metal", "only empty, cool molds can be removed; even cold metal blocks removal");
            Check(Error("CollectionError", 0) == "incomplete" && Error("CollectionError", 1) == "incomplete"
                && Error("CollectionError", 2) == "cool" && Error("CollectionError", 3) == null,
                "collection feedback distinguishes incomplete, soft, and finished casts");
            long elapsed = 0;
            int errors = 0;
            var clientWorld = Proxy<IClientWorldAccessor>((method, _) => method.Name == "get_ElapsedMilliseconds" ? elapsed : null);
            var client = Proxy<ICoreClientAPI>((method, _) => {
                if (method.Name == "TriggerIngameError") errors++;
                return method.Name == "get_World" ? clientWorld : null;
            });
            var feedbackFrame = new BlockEntityMoldFrame { Api = client };
            // Triggers frame feedback for the supplied reason.
            void Report(string reason) => typeof(BlockEntityMoldFrame).GetMethod("Blocked", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(feedbackFrame, new object[] { reason });
            Report("full"); Report("full"); elapsed = 1999; Report("metal");
            Check(errors == 1, "held interactions and changing failure reasons cannot flood feedback during the cooldown");
            elapsed = 2000; Report("cool");
            Check(errors == 2, "feedback becomes available again after two seconds");
            feedbackFrame.Api = api;
            Report("full");
            Check(errors == 2, "the server never emits duplicate client interface errors");
            // Builds block inspection text using the current test selection.
            string Render()
            {
                var text = new StringBuilder();
                frame.GetBlockInfo(player, text);
                return text.ToString();
            }
            // Returns the expected label for a mold in the test stack.
            string Header(int i) => string.Format(CultureInfo.InvariantCulture, entries["moldframe:moldframe-info-slot"],
                i + 1, frame.Count, frame.Molds[i].Mold.GetName());
            foreach (string file in Directory.GetFiles(Path.Combine(repo, "moldframe/assets/moldframe/lang"), "*.json"))
            {
                entries = JObject.Parse(File.ReadAllText(file)).Properties().ToDictionary(p => p.Name, p => (string)p.Value!);
                Check(new[] { "metal", "cool", "incomplete", "full", "unsupported" }.All(reason =>
                    entries.TryGetValue("moldframe:moldframe-error-" + reason, out string? value) && !string.IsNullOrWhiteSpace(value)),
                    Path.GetFileNameWithoutExtension(file) + ": all blocked frame actions have translated feedback");
                entries["metalmold-blockinfo-unitsofmetal"] = "{0}/{4} units of {1} {2} ({3})";
                entries["metalmold-blockinfo-emptymold"] = "0/{0} units of metal";
                entries["liquid"] = "liquid"; entries["soft"] = "soft"; entries["hardened"] = "hardened";
                entries["material-copper"] = "Copper"; entries["Cold"] = "Cold"; entries["{0}°C"] = "{0}°C";
                for (int i = 0; i < frame.Count; i++)
                {
                    selection.SelectionBoxIndex = i + 1;
                    string text = Render();
                    if (!text.StartsWith("<strong>" + Header(i) + "</strong>")
                        || Enumerable.Range(0, frame.Count).Where(j => j != i).Any(j => text.Contains(Header(j))))
                        throw new Exception("Selected mold info includes wrong colors or other slots: " + file);
                    string expected = i switch { 0 => "0/300", 1 => "150/300 units of liquid Copper (900°C)",
                        2 => "300/300 units of soft Copper (500°C)", _ => "300/300 units of hardened Copper (Cold)" };
                    if (!text.Contains(expected)) throw new Exception("Selected mold lost its fill, temperature, or casting state: " + file);
                }
                Check(true, Path.GetFileNameWithoutExtension(file) + ": targeted mold info shows its localized name, color, fill, temperature, and casting state");
            }
            selection.SelectionBoxIndex = 0;
            string overview = Render();
            Check(!overview.Contains("<strong>") && Enumerable.Range(0, frame.Count).All(i => overview.Contains(Header(i))),
                "targeting the frame base retains the overview of all molds");
            selection.SelectionBoxIndex = 2;
            selection.Position = frame.Pos.AddCopy(1, 0, 0);
            Check(frame.SelectedMoldIndex(selection) == -1 && !Render().Contains("<strong>"),
                "a selection on another block cannot highlight this frame or hide its overview");
            selection.Position = frame.Pos.Copy();
            selection.SelectionBoxIndex = 9;
            Check(frame.SelectedMoldIndex(selection) == -1 && !Render().Contains("<strong>"), "stale slot indices safely fall back to the overview");
            entity.BlockSelection = null!;
            Check(!Render().Contains("<strong>") && frame.SelectedMoldIndex(null) == -1, "missing selection retains the overview");
            entity.BlockSelection = selection;
            selection.SelectionBoxIndex = 2;
            frame.TryRemoveMold(0, out _);
            Check(frame.SelectedMoldIndex(selection) == 1 && Render().Contains(Header(1)) && Render().Contains("soft"),
                "selection and info follow compacted slots after a lower mold is removed");
            Check(block.DoPartialSelection(world, frame.Pos) && block.GetSelectionBoxes(access, frame.Pos).Length == frame.Count + 1,
                "the native outline uses individual selection boxes while retaining the frame-base slot");
            frame.Molds.Clear();
            selection.SelectionBoxIndex = 0;
            Check(Render().Length == 0 && block.GetSelectionBoxes(access, frame.Pos).Length == 1,
                "an empty frame has only its base selection and no stale mold info");
        }
        finally
        {
            Lang.ChangeLanguage(previousLocale);
            Lang.AvailableLanguages.Remove(testLocale);
        }
    }

    private sealed class TestMetal : Item
    {
        // Returns the fixture's melting point for casting and cooling checks.
        public override float GetMeltingPoint(IWorldAccessor world, ISlotProvider slots, ItemSlot slot) => 1000;
        // Reads the temperature stored on the fixture stack.
        public override float GetTemperature(IWorldAccessor world, ItemStack stack) => stack.Attributes.GetFloat("testTemperature", 20);
        // Writes the fixture stack's temperature for deterministic cooling checks.
        public override void SetTemperature(IWorldAccessor world, ItemStack stack, float temp, bool delayCooldown = true)
            => stack.Attributes.SetFloat("testTemperature", temp);
    }
}
