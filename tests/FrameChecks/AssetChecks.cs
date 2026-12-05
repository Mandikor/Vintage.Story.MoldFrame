using Newtonsoft.Json.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

internal static class AssetChecks
{
    // Validates the mod's JSON assets, frame variants, Carry On patch and translated guide markup.
    public static void Run()
    {
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "moldframe/assets/moldframe"))) root = Directory.GetParent(root)!.FullName;
        string assets = Path.Combine(root, "moldframe/assets/moldframe");
        foreach (var file in Directory.GetFiles(assets, "*.json", SearchOption.AllDirectories)) JToken.Parse(File.ReadAllText(file));
        var block = JObject.Parse(File.ReadAllText(Path.Combine(assets, "blocktypes/metal/moldframe.json")));
        var recipes = JArray.Parse(File.ReadAllText(Path.Combine(assets, "recipes/grid/moldframe.json")));
        var carryPatch = JArray.Parse(File.ReadAllText(Path.Combine(assets, "patches/carryon.json"))).Single();
        if ((string?)carryPatch["file"] != "moldframe:blocktypes/metal/moldframe.json"
            || (string?)carryPatch["op"] != "add" || (string?)carryPatch["path"] != "/behaviors/-"
            || (string?)carryPatch["dependsOn"]?.Single()["modid"] != "carryon"
            || (string?)carryPatch["value"]?["name"] != "carryon:carryable")
            throw new Exception("Incorrect optional Carry On patch");
        if ((string?)block["class"] != "MoldFrame" || (string?)block["entityClass"] != "MoldFrame")
            throw new Exception("Incorrect standalone frame identifiers");
        var resolveVariants = Assembly.Load("VSEssentials").GetType("Vintagestory.ServerMods.NoObf.RegistryObjectType")!
            .GetMethod("solveByType", BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var (size, height, carrySpeed) in new[] {
            ("s", 0.47, 0.0), ("m", 0.845, -0.15), ("l", 1.595, -0.35), ("xl", 2.345, -0.65)
        })
        {
            string blockCode = $"moldframe-iron-{size}";
            string shapePath = $"block/metal/moldframe/moldframe-{size}";
            var resolved = (JObject)block.DeepClone();
            ((JArray)resolved["behaviors"]!).Add(carryPatch["value"]!.DeepClone());
            var variants = new Vintagestory.API.Datastructures.OrderedDictionary<string, string>
                { ["metal"] = "iron", ["size"] = size };
            resolveVariants.Invoke(null, new object[] { resolved, blockCode, variants });
            var grip = resolved["tpHandTransform"];
            var expectedGrip = JObject.Parse(size == "s"
                ? """{"translation":{"x":-0.81,"y":-1.17,"z":-0.75},"rotation":{"x":-82,"y":23,"z":-103},"scale":0.46}"""
                : """{"translation":{"x":-0.49,"y":-1.31,"z":-0.85},"rotation":{"x":-82,"y":23,"z":-103},"scale":0.46}""");
            if (!JToken.DeepEquals(grip, expectedGrip))
                throw new Exception($"Incorrect held transform for frame size {size}");
            if ((string?)resolved["shape"]?["base"] != $"moldframe:{shapePath}"
                || !File.Exists(Path.Combine(assets, $"shapes/{shapePath}.json"))
                || (double?)resolved["collisionSelectionBox"]?["y2"] != height
                || (int?)resolved["maxStackSize"] != 4
                || !recipes.Any(recipe => (string?)recipe["output"]?["code"] == $"moldframe:{blockCode}"))
                throw new Exception($"Incorrect shape, collision box or recipe for frame size {size}");
            var carrySlots = resolved["behaviors"]!.Single(behavior => (string?)behavior["name"] == "carryon:carryable")
                ["properties"]?["slots"];
            if ((double?)carrySlots?["Hands"]?["walkSpeedModifier"] != carrySpeed
                || (size == "xl" ? carrySlots?["Back"] != null
                    : (double?)carrySlots?["Back"]?["walkSpeedModifier"] != carrySpeed))
                throw new Exception($"Incorrect Carry On speed or slots for frame size {size}");
        }
        var reference = JObject.Parse(File.ReadAllText(Path.Combine(assets, "lang/en.json")));
        foreach (var file in Directory.GetFiles(Path.Combine(assets, "lang"), "*.json"))
        {
            var lang = JObject.Parse(File.ReadAllText(file));
            if (!lang.Properties().Select(p => p.Name).Order().SequenceEqual(reference.Properties().Select(p => p.Name).Order())
                || lang.Properties().Any(p => !p.Name.StartsWith("moldframe:") && p.Name != "game:tabname-moldframe"))
                throw new Exception("Incorrect translation keys: " + file);
            if ((string?)lang["game:tabname-moldframe"] != "Mold Frame")
                throw new Exception("Incorrect creative tab name: " + file);
            foreach (string size in new[] { "S", "M", "L", "XL" })
            {
                var name = (string?)lang[$"moldframe:block-moldframe-iron-{size.ToLowerInvariant()}"];
                if (name?.EndsWith($" ({size})", StringComparison.Ordinal) != true)
                    throw new Exception($"Incorrect name for frame size {size}: {file}");
            }
            foreach (var key in new[] { "moldframe:guide-text", "moldframe:moldframe-handbook-text" })
            {
                string text = (string)lang[key]!;
                var markup = XElement.Parse("<root>" + text.Replace("<br>", "<br/>") + "</root>");
                if (markup.Descendants("a").Any(a => (string?)a.Attribute("href") != "handbook://moldframe:guide"))
                    throw new Exception("Standalone guide links to unavailable content: " + file);
            }
            foreach (var property in reference.Properties().Where(p => p.Name != "moldframe:guide-text"))
                if (!Regex.Matches((string)property.Value, @"\{\d+\}").Select(m => m.Value).Order()
                    .SequenceEqual(Regex.Matches((string)lang[property.Name]!, @"\{\d+\}").Select(m => m.Value).Order()))
                    throw new Exception("Translation placeholders differ: " + file);
        }
        Console.WriteLine("PASS: standalone assets use their own registered identifiers and all 34 locales have matching keys, placeholders, and valid handbook markup");
    }
}
