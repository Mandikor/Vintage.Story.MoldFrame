using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using paxelvanilla.src.config;
using Core = paxelvanilla.src.system.Core;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

internal static class MoldConfigChecks
{
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handler;
        return proxy;
    }
    public static void Run()
    {
        void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS: " + message); }
        var old = JsonConvert.DeserializeObject<ConfigClient>("{ConfigVersion:2,RecipeEnabled:{iron:false}}")!;
        var migrated = new ConfigClient(old);
        Check(migrated.ConfigVersion == 3 && migrated.MoldSingleUse && !migrated.RecipeEnabled["iron"],
            "schema 2 gains MoldSingleUse=true while preserving existing recipe settings");
        var disabled = new ConfigClient(JsonConvert.DeserializeObject<ConfigClient>("{ConfigVersion:3,MoldSingleUse:false}")!);
        Check(!disabled.MoldSingleUse && !new ConfigClient(JsonConvert.DeserializeObject<ConfigClient>(JsonConvert.SerializeObject(disabled))!).MoldSingleUse,
            "explicit MoldSingleUse=false survives normalization and JSON round trips");
        Check(new ConfigClient(null!).MoldSingleUse, "new configurations default to single-use molds");
        string repo = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(repo, "paxelvanilla/assets")))
            repo = Directory.GetParent(repo)?.FullName ?? throw new Exception("Repository not found");
        string assets = Path.Combine(repo, "paxelvanilla/assets/paxelvanilla");
        var definition = JObject.Parse(File.ReadAllText(Path.Combine(assets, "blocktypes/clay/fired/toolmold-fired.json")));
        var patches = JArray.Parse(File.ReadAllText(Path.Combine(assets, "patches/mold-single-use.json")));
        var resolve = Assembly.Load("VSEssentials").GetType("Vintagestory.ServerMods.NoObf.RegistryObjectType")!
            .GetMethod("solveByType", BindingFlags.NonPublic | BindingFlags.Static)!;
        var gameAssembly = Assembly.Load("VSEssentials");
        var patchSpecType = gameAssembly.GetType("Vintagestory.ServerMods.NoObf.JsonPatch")!;
        var loaderType = gameAssembly.GetType("Vintagestory.ServerMods.NoObf.ModJsonPatchLoader")!;
        var patchLoader = Activator.CreateInstance(loaderType)!;
        var createOperation = loaderType.GetMethod("CreateOperation", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var patchAssembly = Assembly.Load("Tavis.JsonPatch");
        var operationType = patchAssembly.GetType("JsonPatch.Operations.Abstractions.Operation")!;
        var documentType = patchAssembly.GetType("Tavis.PatchDocument")!;
        ConfigClient source = null!, stored = null!;
        var flags = new TreeAttribute();
        var events = Proxy<IEventAPI>((method, _) => method.ReturnType == typeof(long) ? 1L : null);
        var access = Proxy<IBlockAccessor>((_, _) => null);
        var world = Proxy<IWorldAccessor>((method, _) => method.Name switch {
            "get_Config" => flags, "get_BlockAccessor" => access, "get_Side" => EnumAppSide.Server, _ => null
        });
        var api = Proxy<ICoreAPI>((method, args) => {
            if (method.Name == "StoreModConfig") { stored = (ConfigClient)args![0]!; return null; }
            return method.Name switch {
                "LoadModConfig" => source, "get_World" => world, "get_Event" => events,
                "get_ObjectCache" => new Dictionary<string, object>(), "get_Side" => EnumAppSide.Server, _ => null
            };
        });
        var previous = Core.ConfigClient;
        string previousLocale = Lang.CurrentLocale;
        const string testLocale = "paxel-mold-config-tests";
        var english = JObject.Parse(File.ReadAllText(Path.Combine(assets, "lang/en.json")));
        var translation = Proxy<ITranslationService>((method, args) => method.Name switch {
            "HasTranslation" => true,
            "Get" or "GetMatching" or "GetMatchingIfExists" => (string?)english[(string)args![0]!] ?? (string)args[0]!,
            _ => null
        });
        Lang.AvailableLanguages.Add(testLocale, translation);
        Lang.ChangeLanguage(testLocale);
        try
        {
            foreach (bool singleUse in new[] { true, false })
            {
                source = new ConfigClient { ConfigVersion = 2, MoldSingleUse = singleUse };
                new Core().StartPre(api);
                Check(flags.HasAttribute("Paxel.Mold.SingleUse") && flags.GetBool("Paxel.Mold.SingleUse") == singleUse
                    && stored.ConfigVersion == 3 && stored.MoldSingleUse == singleUse,
                    $"MoldSingleUse={singleUse}: startup saves the normalized config and publishes the patch condition");
                var patched = (JObject)definition.DeepClone();
                foreach (var patch in patches)
                {
                    if ((string?)patch["op"] != "replace" || (string?)patch["side"] != "server"
                        || (string?)patch["file"] != "paxelvanilla:blocktypes/clay/fired/toolmold-fired.json"
                        || (string?)patch["condition"]?["when"] != "Paxel.Mold.SingleUse")
                        throw new Exception("Unexpected mold patch contract");
                    if (singleUse.ToString().ToLowerInvariant() != (string?)patch["condition"]!["isValue"]) continue;
                    // Exercise the game operation factory and JSON pointer engine, including literal * keys.
                    object spec = JsonConvert.DeserializeObject(patch.ToString(), patchSpecType)!;
                    object[] parameters = { spec, new AssetLocation("paxelvanilla:patches/mold-single-use.json"), 0, 0 };
                    object operation = createOperation.Invoke(patchLoader, parameters)!;
                    if ((int)parameters[3] != 0 || operation == null) throw new Exception("Native patch creation failed");
                    var operations = Array.CreateInstance(operationType, 1);
                    operations.SetValue(operation, 0);
                    object document = Activator.CreateInstance(documentType, new object[] { operations })!;
                    documentType.GetMethod("ApplyTo", new[] { typeof(JToken) })!.Invoke(document, new object[] { patched });
                }
                foreach (string color in definition["variantgroups"]![0]!["states"]!.Select(token => token.ToString()))
                {
                    string code = "toolmold-" + color + "-fired-paxel";
                    var resolved = (JObject)patched.DeepClone();
                    var variant = new Vintagestory.API.Datastructures.OrderedDictionary<string, string>();
                    variant.Add("color", color); variant.Add("materialtype", "fired"); variant.Add("tooltype", "paxel");
                    resolve.Invoke(null, new object[] { resolved, code, variant });
                    var block = new BlockPaxelToolMold { BlockId = 1, Code = new AssetLocation("paxelvanilla", code),
                        Variant = new(new Dictionary<string, string> { ["color"] = color, ["materialtype"] = "fired", ["tooltype"] = "paxel" }),
                        Attributes = new JsonObject(resolved["attributes"]!) };
                    bool expected = singleUse && color != "fire";
                    // Native initialization is the standalone path; FrameMold.Attach is the frame path.
                    var native = new BlockEntityToolMold { Block = block, Pos = new BlockPos(1, 2, 3), FillLevel = 300 };
                    native.Initialize(api);
                    var framed = new FrameMold { Mold = new ItemStack(block), FillLevel = 300 };
                    framed.Attach(api, native.Pos);
                    string textKey = (string)resolved["attributes"]!["handbook"]!["extraSections"]![0]!["text"]!;
                    Check(native.BreaksWhenFilled == expected && framed.BreaksWhenFilled == expected
                        && native.GetStateAwareMold().Length == (expected ? 0 : 1)
                        && framed.GetStateAwareMold().Length == (expected ? 0 : 1)
                        && (singleUse || textKey == "paxelvanilla:paxelmold-reusable-config-handbook-text"),
                        $"MoldSingleUse={singleUse}, {color}: standalone and frame agree on consumption; fire clay is always retained");
                    if (!expected && !block.GetItemDescText().Contains(Lang.Get("paxelvanilla:paxelmold-reusable-description")))
                        throw new Exception("Reusable mold tooltip incorrectly describes single use");
                    var state = new TreeAttribute();
                    native.ToTreeAttributes(state);
                    var loaded = new FrameMold { Mold = new ItemStack(block), Block = block };
                    loaded.FromTreeAttributes(state, world);
                    loaded.Attach(api, native.Pos);
                    Check(loaded.BreaksWhenFilled == expected && loaded.FillLevel == 300,
                        $"MoldSingleUse={singleUse}, {color}: restored molds use the current block rules without losing their fill");
                }
            }
        }
        finally
        {
            Core.ConfigClient = previous;
            Lang.ChangeLanguage(previousLocale);
            Lang.AvailableLanguages.Remove(testLocale);
        }
    }
}
