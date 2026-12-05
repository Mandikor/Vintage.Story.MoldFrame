using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

internal static class FrameGuiChecks
{
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handler; return proxy;
    }

    public static void Run()
    {
        void Check(bool ok, string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS: " + label); }
        var blocks = new Dictionary<int, Block>();
        var frameBlock = new BlockMoldFrame { BlockId = 10, Code = new AssetLocation("paxelvanilla:moldframe-iron"),
            CollectibleBehaviors = Array.Empty<CollectibleBehavior>() };
        Block Mold(int id, string domain, string type, string color) => new BlockToolMold {
            BlockId = id, Code = new AssetLocation(domain, $"toolmold-{color}-fired-{type}"),
            Variant = new(new Dictionary<string, string> { ["materialtype"] = "fired", ["tooltype"] = type }),
            Attributes = new JsonObject(JObject.Parse("{requiredUnits:100,fillHeight:1}")),
            Shape = new CompositeShape { Base = new AssetLocation("test:shape") }
        };
        blocks[1] = Mold(1, "paxelvanilla", "paxel", "blue");
        blocks[2] = Mold(2, "game", "axe", "red");
        blocks[3] = Mold(3, "game", "shovel", "brown");
        var world = Proxy<IClientWorldAccessor>((method, args) => method.Name switch {
            "get_Side" => EnumAppSide.Client,
            "GetBlock" => args![0] is int id ? blocks.GetValueOrDefault(id) : blocks.Values.FirstOrDefault(b => b.Code.Equals(args[0])),
            _ => null
        });
        var sources = blocks.Values.Append(frameBlock).ToDictionary(b => b, b => Proxy<ITexPositionSource>((method, _) =>
            method.Name == "get_Item" ? new TextureAtlasPosition { atlasTextureId = b.Id } : null));
        int tessellations = 0;
        var tessellator = Proxy<ITesselatorAPI>((method, args) => {
            if (method.Name == "GetTextureSource") return sources[(Block)args![0]!];
            if (method.Name == "TesselateShape")
            {
                tessellations++;
                var part = new MeshData(4, 6); part.AddVertex(0, 0, 0, 0, 0);
                args![2] = part;
                return null;
            }
            return null;
        });
        var atlas = Proxy<IBlockTextureAtlasAPI>((method, _) => method.Name == "get_Size" ? new Size2i(1024, 1024) : null);
        var asset = Proxy<IAsset>((method, _) => method.Name == "ToObject"
            ? JsonConvert.DeserializeObject<Shape>("{elements:[]}") : null);
        var assets = Proxy<IAssetManager>((method, _) => method.Name == "TryGet" ? asset : null);
        var uploaded = new List<MultiTextureMeshRef>();
        var render = Proxy<IRenderAPI>((method, args) => {
            if (method.Name != "UploadMultiTextureMesh") return null;
            var reference = new MultiTextureMeshRef(Array.Empty<MeshRef>(), Array.Empty<int>());
            uploaded.Add(reference); return reference;
        });
        var client = Proxy<ICoreClientAPI>((method, _) => method.Name switch {
            "get_Side" => EnumAppSide.Client,
            "get_World" => world, "get_Assets" => assets, "get_Tesselator" => tessellator,
            "get_BlockTextureAtlas" => atlas, "get_Render" => render, _ => null
        });
        var contents = new BlockEntityMoldFrame { Api = client, Block = frameBlock, Pos = new BlockPos(0, 0, 0) };
        foreach (var block in blocks.Values)
        {
            var mold = new FrameMold { Mold = new ItemStack(block), Block = block };
            mold.Attach(client, contents.Pos); contents.Molds.Add(mold);
        }
        var mesh = BlockEntityMoldFrame.CreateContentsMesh(client, frameBlock, contents.Molds);
        Check(mesh.VerticesCount == 4 && Math.Abs(mesh.xyz[4] - 1.3f / 16) < 0.00001f
            && Math.Abs(mesh.xyz[7] - 4.3f / 16) < 0.00001f && Math.Abs(mesh.xyz[10] - 6.3f / 16) < 0.00001f,
            "shared frame geometry stacks Paxel and native molds at their actual heights");
        ItemStack Pack()
        {
            var stack = new ItemStack(frameBlock); var saved = new TreeAttribute(); contents.WriteContents(saved);
            stack.Attributes["paxelMolds"] = saved; return stack;
        }
        var packed = Pack(); string before = packed.Attributes.ToJsonToken();
        var info = new ItemRenderInfo();
        frameBlock.OnBeforeRender(client, packed, EnumItemRenderTarget.Gui, ref info);
        var first = info.ModelRef;
        int built = tessellations;
        frameBlock.OnBeforeRender(client, packed, EnumItemRenderTarget.Gui, ref info);
        Check(first != null && ReferenceEquals(first, info.ModelRef) && uploaded.Count == 1 && tessellations == built,
            "packed GUI frames reuse their uploaded mesh without rebuilding unchanged contents");
        Check(packed.Attributes.ToJsonToken() == before, "rendering packed frames leaves saved molds and fill data unchanged");
        contents.Molds.RemoveAt(1);
        frameBlock.OnBeforeRender(client, Pack(), EnumItemRenderTarget.Gui, ref info);
        Check(uploaded.Count == 2 && !ReferenceEquals(first, info.ModelRef), "removing a mold selects a different GUI mesh");
        var emptyInfo = new ItemRenderInfo();
        frameBlock.OnBeforeRender(client, new ItemStack(frameBlock), EnumItemRenderTarget.Gui, ref emptyInfo);
        Check(emptyInfo.ModelRef == null, "empty frames retain their default GUI model");
        var groundInfo = new ItemRenderInfo();
        frameBlock.OnBeforeRender(client, packed, EnumItemRenderTarget.Ground, ref groundInfo);
        Check(ReferenceEquals(groundInfo.ModelRef, first) && uploaded.Count == 2, "dropped frames show their contents using the same cached mesh as the GUI");
        Check(packed.Attributes.ToJsonToken() == before, "dropped-frame rendering preserves saved molds and fill data");
        var emptyGroundInfo = new ItemRenderInfo();
        frameBlock.OnBeforeRender(client, new ItemStack(frameBlock), EnumItemRenderTarget.Ground, ref emptyGroundInfo);
        Check(emptyGroundInfo.ModelRef == null, "empty dropped frames retain their default model");
        for (int mask = 0; mask < 64; mask++)
        {
            contents.Molds.Clear();
            for (int i = 0; i < 6; i++)
            {
                var block = blocks[(mask & (1 << i)) == 0 ? 2 : 3];
                var mold = new FrameMold { Mold = new ItemStack(block), Block = block };
                mold.Attach(client, contents.Pos); contents.Molds.Add(mold);
            }
            frameBlock.OnBeforeRender(client, Pack(), EnumItemRenderTarget.Gui, ref info);
        }
        Check(first!.Disposed && uploaded.Count(m => !m.Disposed) == 64, "GUI cache evicts old meshes and keeps at most 64 uploaded models");
        frameBlock.OnUnloaded(client);
        Check(uploaded.All(m => m.Disposed), "unloading the frame releases cached GUI meshes");
    }
}
