using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

internal static class HandbookChecks
{
    public static void Run()
    {
        string repo = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(repo, "paxelvanilla", "assets")))
            repo = Directory.GetParent(repo)?.FullName ?? throw new Exception("Repository not found");
        string assets = Path.Combine(repo, "paxelvanilla/assets/paxelvanilla");
        string titleKey = "paxelvanilla:moldframe-handbook-title", textKey = "paxelvanilla:moldframe-handbook-text";
        var frame = JObject.Parse(File.ReadAllText(Path.Combine(assets, "blocktypes/metal/moldframe.json")));
        var section = frame["attributes"]!["handbook"]!["extraSections"]!.Single();
        if ((string?)section["title"] != titleKey || (string?)section["text"] != textKey)
            throw new Exception("Frame handbook section does not reference the localized title and body");
        var files = Directory.GetFiles(Path.Combine(assets, "lang"), "*.json");
        var reference = JObject.Parse(File.ReadAllText(Path.Combine(assets, "lang/en.json")));
        var keys = reference.Properties().Select(p => p.Name).ToHashSet();
        var guide = JObject.Parse(File.ReadAllText(Path.Combine(assets, "config/handbook/paxel-guide.json")));
        string guideCode = (string)guide["pageCode"]!, guideText = (string)guide["text"]!;
        var destinations = new HashSet<string>();
        foreach (var target in new[] {
            ("item", "paxel-copper"), ("item", "paxelhead-copper"),
            ("block", "toolmold-blue-raw-paxel"), ("block", "toolmold-blue-fired-paxel"),
            ("block", "toolmold-fire-fired-paxel"), ("block", "moldframe-iron") })
        {
            var location = new AssetLocation("paxelvanilla", target.Item2);
            var stack = target.Item1 == "item" ? new ItemStack(new Item { ItemId = 1, Code = location })
                : new ItemStack(new Block { BlockId = 1, Code = location });
            destinations.Add(GuiHandbookItemStackPage.PageCodeForStack(stack));
        }
        string[] bodyKeys = { textKey, "paxelvanilla:paxel-handbook-text", "paxelvanilla:paxelhead-handbook-text",
            "paxelvanilla:paxelmold-raw-handbook-text", "paxelvanilla:paxelmold-single-handbook-text",
            "paxelvanilla:paxelmold-reusable-handbook-text", "paxelvanilla:paxelmold-reusable-config-handbook-text", guideText };
        foreach (string file in files)
        {
            var language = JObject.Parse(File.ReadAllText(file));
            if (!keys.SetEquals(language.Properties().Select(p => p.Name)))
                throw new Exception($"Localization keys differ in {file}");
            if (string.IsNullOrWhiteSpace((string?)language[titleKey])) throw new Exception($"Missing frame title in {file}");
            if (string.IsNullOrWhiteSpace((string?)language[(string)guide["title"]!])) throw new Exception($"Missing guide title in {file}");
            foreach (string bodyKey in bodyKeys)
            {
            string body = (string?)language[bodyKey] ?? throw new Exception($"Missing handbook body {bodyKey} in {file}");
            // These entries use an XML-compatible VTML subset, apart from unclosed br tags.
            var markup = XElement.Parse("<root>" + body.Replace("<br>", "<br/>") + "</root>");
            if (markup.Descendants().Any(e => e.Name.LocalName is not ("strong" or "br" or "hk" or "a")))
                throw new Exception($"Unexpected VTML tag in {file}");
            if (Regex.IsMatch(body, "\\{[A-Z]\\}")) throw new Exception($"Unresolved placeholder in {file}");
            var links = markup.Descendants("a").Select(e => (string?)e.Attribute("href")).ToArray();
            if (links.Any(link => link == null || !link.StartsWith("handbook://")))
                throw new Exception($"Invalid handbook URL in {file}");
            if (bodyKey != guideText)
            {
                if (links.Length != 1 || links[0] != "handbook://" + guideCode || body.Length > 1000)
                    throw new Exception($"Item entry must be concise and link back to the guide: {file}, {bodyKey}");
                continue;
            }
            if (!destinations.SetEquals(links.Select(link => link!.Substring("handbook://".Length))))
                throw new Exception($"Guide links do not match native item page codes in {file}");
            var moldLabels = markup.Descendants("a").Where(e => ((string?)e.Attribute("href"))?.Contains(":toolmold-") == true)
                .Select(e => e.Value).ToArray();
            if (moldLabels.Length != 3 || moldLabels.Distinct().Count() != 3
                || moldLabels.Any(label => Regex.IsMatch(label, "[()（）]")))
                throw new Exception($"Guide mold links must use distinct generic labels without clay-color qualifiers in {file}");
            var hotkeys = markup.Descendants("hk").Select(e => e.Value).ToArray();
            if (hotkeys.Count(k => k == "rightmouse") != 3 || hotkeys.Count(k => k == "ctrl") != 1
                || hotkeys.Count(k => k == "toolmodeselect") != 1 || hotkeys.Count(k => k == "paxelvanilla-singleblock") != 1 || hotkeys.Length != 6)
                throw new Exception($"Missing or invalid hotkey symbols in {file}");
            if (!body.Contains("300") || !Regex.IsMatch(body, "1[., ]?200") || !body.Contains("256") || !body.Contains("20"))
                throw new Exception($"Missing handbook sections or metal quantities in {file}");
            }
        }
        var solver = Assembly.Load("VSEssentials").GetType("Vintagestory.ServerMods.NoObf.RegistryObjectType")!
            .GetMethod("solveByType", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (string path in new[] { "itemtypes/tool/paxel-vanilla.json", "itemtypes/toolhead/paxelhead-vanilla.json",
            "blocktypes/clay/raw/toolmold-raw.json", "blocktypes/clay/fired/toolmold-fired.json", "blocktypes/metal/moldframe.json" })
        {
            var definition = JObject.Parse(File.ReadAllText(Path.Combine(assets, path)));
            var variants = new List<Dictionary<string, string>> { new() };
            foreach (var group in definition["variantgroups"]!)
                variants = variants.SelectMany(v => group["states"]!.Select(state => new Dictionary<string, string>(v) {
                    [(string)group["code"]!] = (string)state! })).ToList();
            foreach (var variant in variants)
            {
                string code = definition["code"] + string.Concat(variant.Values.Select(v => "-" + v));
                var resolved = (JObject)definition.DeepClone();
                var substitutions = new Vintagestory.API.Datastructures.OrderedDictionary<string, string>();
                foreach (var pair in variant) substitutions.Add(pair.Key, pair.Value);
                solver.Invoke(null, new object[] { resolved, code, substitutions });
                var entry = resolved["attributes"]!["handbook"]!["extraSections"]!.Single();
                if (!keys.Contains((string)entry["title"]!) || !bodyKeys.Contains((string)entry["text"]!))
                    throw new Exception($"Unresolved handbook section for {code}");
                if (path.Contains("/fired/") && (string)entry["text"]! != (variant["color"] == "fire"
                    ? "paxelvanilla:paxelmold-reusable-handbook-text" : "paxelvanilla:paxelmold-single-handbook-text"))
                    throw new Exception($"Wrong single-use/reusable mold description for {code}");
            }
        }
        Console.WriteLine($"PASS: guide and concise item entries resolve in all {files.Length} locales with native page links, hotkeys, and matching variant sections");
    }
}
