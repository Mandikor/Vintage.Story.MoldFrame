using System.Reflection;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using Vintagestory.API.Common;

internal static class ShapeAssetChecks
{
    public static void Run()
    {
        string repo = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(repo, "paxelvanilla", "assets")))
            repo = Directory.GetParent(repo)?.FullName ?? throw new Exception("Repository not found");
        string assets = Path.Combine(repo, "paxelvanilla/assets/paxelvanilla");
        string game = Path.Combine(Environment.GetEnvironmentVariable("VINTAGE_STORY")!, "assets");
        var problems = new HashSet<string>();
        var solver = Assembly.Load("VSEssentials").GetType("Vintagestory.ServerMods.NoObf.RegistryObjectType")!
            .GetMethod("solveByType", BindingFlags.NonPublic | BindingFlags.Static)!;
        int variants = 0;
        string Expand(string value, Dictionary<string, string> variant)
            => variant.Aggregate(value, (text, pair) => text.Replace("{" + pair.Key + "}", pair.Value));
        string? Resolve(string code, string category, string extension)
        {
            var split = code.Split(':', 2);
            string domain = split.Length == 2 ? split[0] : "paxelvanilla";
            string path = split[^1];
            if (!path.EndsWith(extension)) path += extension;
            var roots = domain == "paxelvanilla" ? new[] { assets }
                : domain == "game" ? Directory.GetDirectories(game) : Array.Empty<string>();
            return roots.Select(root => Path.Combine(root, category, path.Replace('/', Path.DirectorySeparatorChar))).FirstOrDefault(File.Exists);
        }
        bool Matches(string pattern, string code) => Vintagestory.API.Util.WildcardUtil.Match(pattern, code);
        JToken? Select(JObject definition, string property, string code)
            => (definition.GetValue(property + "ByType", StringComparison.OrdinalIgnoreCase) as JObject)?.Properties()
                .FirstOrDefault(p => Matches(p.Name, code))?.Value ?? definition.GetValue(property, StringComparison.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(assets, "*.json", SearchOption.AllDirectories))
            try {
                var document = JToken.Parse(File.ReadAllText(file));
                // Also cover shape references outside the main collectible model, such as ground storage and shattered molds.
                foreach (var property in (document as JContainer)?.Descendants().OfType<JProperty>() ?? Enumerable.Empty<JProperty>())
                {
                    bool isShape = property.Name == "stackingModel" || property.Name == "base"
                        && property.Path.Contains("shape", StringComparison.OrdinalIgnoreCase)
                        && !property.Path.Contains("texture", StringComparison.OrdinalIgnoreCase);
                    string? reference = isShape && property.Value.Type == JTokenType.String ? (string?)property.Value : null;
                    if (reference != null && !reference.Contains('{') && Resolve(reference, "shapes", ".json") == null)
                        problems.Add($"{Path.GetRelativePath(assets, file)}: missing auxiliary shape {reference}");
                }
            }
            catch (Exception e) { problems.Add($"{Path.GetRelativePath(assets, file)}: {e.Message}"); }
        foreach (string file in new[] { "blocktypes", "itemtypes" }.SelectMany(dir => Directory.GetFiles(Path.Combine(assets, dir), "*.json", SearchOption.AllDirectories)))
        {
            var definition = JObject.Parse(File.ReadAllText(file));
            var combinations = new List<Dictionary<string, string>> { new() };
            foreach (var group in definition["variantgroups"] ?? new JArray())
                combinations = combinations.SelectMany(v => group["states"]!.Select(state => {
                    var next = new Dictionary<string, string>(v) { [group["code"]!.ToString()] = state.ToString() }; return next;
                })).ToList();
            foreach (var variant in combinations)
            {
                variants++;
                string code = definition["code"] + string.Concat(variant.Values.Select(v => "-" + v));
                var resolved = (JObject)definition.DeepClone();
                var substitutions = new Vintagestory.API.Datastructures.OrderedDictionary<string, string>();
                foreach (var pair in variant) substitutions.Add(pair.Key, pair.Value);
                // Use the native resolver so nested ByType rules and object merging match the game.
                solver.Invoke(null, new object[] { resolved, code, substitutions });
                var textures = (JObject?)Select(resolved, "textures", code) ?? new JObject();
                var shapeToken = Select(resolved, "shape", code);
                if ((string?)definition["code"] == "paxel")
                {
                    string material = variant["material"], stone = material.Replace("bone-", "");
                    bool isStone = new[] { "andesite", "basalt", "chert", "flint", "granite", "obsidian", "peridotite" }.Contains(stone);
                    string expected = isStone ? stone == "flint" ? "game:block/stone/flint" : $"game:block/stone/rock/{stone}1"
                        : $"game:block/metal/ingot/{material}";
                    string handle = material.StartsWith("bone-") ? "game:block/creature/bone-yellow"
                        : material is "iron" or "meteoriciron" or "steel" ? "game:block/metal/tarnished/rusty-iron" : "game:item/tool/handle";
                    if ((string?)textures["material"]?["base"] != expected
                        || isStone && (string?)textures["resin"]?["base"] != expected
                        || (string?)textures["handle"]?["base"] != handle
                        || (string?)textures["string"]?["base"] != (isStone ? "game:item/resource/rope" : "game:item/resource/string"))
                        problems.Add($"{code}: grouped textures changed material, resin, handle, or binding");
                }
                if (shapeToken?["base"] == null) continue;
                string shapeCode = Expand(shapeToken["base"]!.ToString(), variant);
                string? shapePath = Resolve(shapeCode, "shapes", ".json");
                if (shapePath == null) { problems.Add($"{code}: missing shape {shapeCode}"); continue; }
                var shape = JObject.Parse(File.ReadAllText(shapePath));
                var shapeTextures = shape["textures"] as JObject ?? new JObject();
                foreach (string key in shape.SelectTokens("$..faces.*").Where(face => (bool?)face["enabled"] != false)
                    .Select(face => face["texture"]?.ToString().TrimStart('#')).Where(key => key != null && key != "null").Distinct()!)
                {
                    string? texture = (textures[key] ?? textures["all"])?["base"]?.ToString() ?? shapeTextures[key]?.ToString();
                    if (texture == null) { problems.Add($"{code}: undefined texture slot {key}"); continue; }
                    texture = Expand(texture, variant);
                    // Shape texture paths without a domain use game assets in Vintage Story.
                    if (!texture.Contains(':')) texture = "game:" + texture;
                    if (Resolve(texture, "textures", ".png") == null) problems.Add($"{code}: missing texture {key}={texture}");
                }
            }
        }
        if (problems.Count > 0) throw new Exception("Shape asset audit failed:\n" + string.Join("\n", problems));
        Console.WriteLine($"PASS: all JSON assets parse and {variants} collectible variants resolve their shapes and visible textures");

        var remap = typeof(BlockEntityMoldFrame).GetMethod("Remap", BindingFlags.NonPublic | BindingFlags.Static)!;
        IEnumerable<ShapeElement> Walk(ShapeElement[]? elements) => elements == null ? Array.Empty<ShapeElement>()
            : elements.SelectMany(element => new[] { element }.Concat(Walk(element.Children)));
        var sources = new[] { Path.Combine(assets, "shapes/block/clay/mold/paxelhead.json") }
            .Concat(new[] { "axe", "pickaxe", "shovel", "blade-falx", "hammer", "hoe", "prospectingpick", "lamellae" }
                .Select(name => Path.Combine(game, "survival/shapes/block/clay/mold", name + ".json")));
        foreach (string path in sources)
        {
            var shape = JsonConvert.DeserializeObject<Shape>(File.ReadAllText(path))!;
            foreach (var root in shape.Elements) root.TrimTextureNamesAndResolveFaces();
            for (int slot = 0; slot < BlockEntityMoldFrame.MaxMolds; slot++)
            {
                var clone = shape.Clone();
                remap.Invoke(null, new object[] { clone.Elements, slot });
                var faces = Walk(clone.Elements).SelectMany(e => e.FacesResolved ?? Array.Empty<ShapeElementFace>()).Where(f => f != null);
                if (faces.Any(f => f.Texture == "other" || f.Texture == "floor")
                    || !faces.Any(f => f.Texture == $"slot{slot}floor") || !faces.Any(f => f.Texture == $"slot{slot}other"))
                    throw new Exception($"{path}: slot {slot} lost its individual clay textures");
                if (Walk(shape.Elements).SelectMany(e => e.FacesResolved ?? Array.Empty<ShapeElementFace>())
                    .Where(f => f != null).Any(f => f.Texture.StartsWith("slot")))
                    throw new Exception("Remapping modified the original shape");
            }
        }
        Console.WriteLine("PASS: original Paxel and eight native mold models retain independent colors in all six slots without modifying shared shapes");
    }
}
