using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using paxelvanilla.src.system;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

internal static class FrameHandbookChecks
{
    private static readonly List<ItemStack[]> slides = new();
    private static bool CaptureSlides(List<ItemStack> stacks) { slides.Add(stacks.ToArray()); return false; }
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handle) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>(); ((StubProxy)(object)proxy).Handle = handle; return proxy;
    }

    public static void Run()
    {
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
        string repo = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(repo, "paxelvanilla/assets"))) repo = Directory.GetParent(repo)!.FullName;
        string assets = Path.Combine(repo, "paxelvanilla/assets/paxelvanilla");
        var definition = JObject.Parse(File.ReadAllText(Path.Combine(assets, "blocktypes/metal/moldframe.json")));
        Check(definition["variantgroups"]!.Count() == 1 && (string?)definition["variantgroups"]![0]!["code"] == "metal"
            && !((JObject)definition["textures"]!).ContainsKey("other") && !((JObject)definition["textures"]!).ContainsKey("floor"),
            "frame definition keeps only the metal variant and removes unused clay textures");
        var frame = new BlockMoldFrame { BlockId = 1, Code = new AssetLocation("paxelvanilla:moldframe-iron"), Attributes = new JsonObject(new JObject()) };
        var rack = new BlockMoldRack { BlockId = 2, Code = new AssetLocation("game:moldrack"), Attributes = new JsonObject(new JObject()) };
        var allStacks = new[] { new ItemStack(frame), new ItemStack(rack) };
        var world = Proxy<IClientWorldAccessor>((method, _) => method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null);
        var logger = Proxy<ILogger>((method, args) => { if (method.Name.Contains("Warning")) throw new Exception("Unexpected handbook warning: " + args![0]); return null; });
        var api = Proxy<ICoreClientAPI>((method, _) => method.Name switch { "get_World" => world, "get_Logger" => logger, _ => null });
        const string locale = "paxel-frame-container-tests";
        string previous = Lang.CurrentLocale;
        var translation = Proxy<ITranslationService>((method, args) => method.Name switch {
            "Get" or "GetMatching" or "GetMatchingIfExists" => (string)args![0]!, "HasTranslation" => true,
            _ => method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null
        });
        Lang.AvailableLanguages.Add(locale, translation); Lang.ChangeLanguage(locale);
        var system = new MoldFrameHandbookSystem();
        var capture = new Harmony("paxel.tests.handbookcontainers");
        var native = AccessTools.Method(typeof(CollectibleBehaviorHandbookTextAndExtraInfo), "addStorableInfo");
        var slideshow = AccessTools.Method(typeof(CollectibleBehaviorHandbookTextAndExtraInfo), "AddSlideShowComponent");
        List<RichTextComponentBase> Render(Block mold, ItemStack[]? candidates = null)
        {
            slides.Clear();
            var components = new List<RichTextComponentBase>();
            native.Invoke(new CollectibleBehaviorHandbookTextAndExtraInfo(mold), new object[] {
                api, candidates ?? allStacks, new ActionConsumable<string>(_ => true), new ItemStack(mold), components, 10f });
            return components;
        }
        BlockToolMold Mold(string domain, string tool, string state = "fired") => new() {
            BlockId = 10, Code = new AssetLocation(domain, "toolmold-blue-" + state + "-" + tool),
            Variant = new(new Dictionary<string, string> { ["materialtype"] = state, ["tooltype"] = tool }),
            Attributes = new JsonObject(JObject.Parse("{moldrackable:true}"))
        };
        try
        {
            capture.Patch(slideshow, prefix: new HarmonyMethod(typeof(FrameHandbookChecks), nameof(CaptureSlides)));
            system.StartClientSide(api);
            foreach (string tool in new[] { "axe", "pickaxe", "shovel", "blade-falx", "hammer", "hoe", "prospectingpick", "lamellae", "paxel" })
            {
                var components = Render(Mold(tool == "paxel" ? "paxelvanilla" : "game", tool));
                Check(slides.Count == 1 && slides[0].Count(s => s.Block == frame) == 1 && slides[0].Any(s => s.Block == rack)
                    && components.OfType<RichTextComponent>().Any(c => c.DisplayText.Contains("handbook-storable-displaycontainers")),
                    tool + ": native display-container row includes one frame and preserves the existing mold rack");
            }
            foreach (var mold in new Block[] { Mold("game", "helvehammer"), Mold("game", "anvil"), Mold("game", "axe", "raw"),
                new BlockIngotMold { BlockId = 11, Code = new AssetLocation("game:ingotmold-blue-fired"), Attributes = new JsonObject(new JObject()) } })
            {
                Render(mold);
                Check(slides.All(group => group.All(s => s.Block != frame)), mold.Code.Path + ": unsupported forms do not advertise the frame");
            }
            Render(Mold("game", "axe"), new[] { new ItemStack(frame), new ItemStack(frame) });
            Check(slides.Count == 1 && slides[0].Length == 1 && slides[0][0].Block == frame,
                "the native display row also works without other containers and deduplicates the frame");
            system.Dispose();
            Render(Mold("game", "axe"));
            Check(slides.Single().All(s => s.Block != frame), "disposing the handbook integration restores the unmodified native row");
        }
        finally
        {
            system.Dispose(); capture.UnpatchAll(capture.Id);
            Lang.ChangeLanguage(previous); Lang.AvailableLanguages.Remove(locale);
        }
    }
}
