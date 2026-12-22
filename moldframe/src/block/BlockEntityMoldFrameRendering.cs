using System;
using System.Linq;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace moldframe.src.block;

public partial class BlockEntityMoldFrame
{
    private readonly List<ToolMoldRenderer> renderers = new();
    private MeshData? mesh;
    private string? meshKey;

    // Rebuilds client-side render state for the current stack of molds.
    private void Rebuild()
    {
        if (Api is not ICoreClientAPI client) return;
        string key = Block.Code + ":" + MeshAngle + ":" + string.Join(",", Molds.Select(m => m.Mold.Collectible.Code));
        if (mesh != null && meshKey == key)
        {
            UpdateRenderers();
            return;
        }
        mesh = null;
        meshKey = key;
        DisposeRenderers();
        mesh = CreateContentsMesh(client, Block, Molds);
        int i = 0;
        foreach (var placement in FrameMoldLayout.Arrange(Molds))
        {
            var mold = Molds[i++];
            mold.MeshAngle = MeshAngle;
            var renderer = new ToolMoldRenderer(mold, client,
                mold.IsIngot ? new[] { placement.MetalQuad() } : mold.FillQuads);
            renderers.Add(renderer);
            client.Event.RegisterRenderer(renderer, EnumRenderStage.Opaque, "moldframe");
        }
        UpdateRenderers();
    }

    // Geometry only: shared by the placed block and packed GUI item; no ticks or metal renderers.
    // Combines the frame and stacked mold meshes for terrain and item rendering.
    public static MeshData CreateContentsMesh(ICoreClientAPI client, Block frameBlock, List<FrameMold> molds)
    {
        var modelPath = frameBlock.Shape.Base.Clone().WithPathPrefixOnce("shapes/").WithPathAppendixOnce(".json");
        var shape = Shape.TryGet(client, modelPath).Clone();
        client.Tesselator.TesselateShape("moldframe", shape, out var result, client.Tesselator.GetTextureSource(frameBlock));
        var layout = FrameMoldLayout.Arrange(molds).ToArray();
        for (int i = 0; i < molds.Count; i++)
        {
            var block = molds[i].Mold.Block;
            var model = block.Shape;
            var path = model.Base.Clone().WithPathPrefixOnce("shapes/").WithPathAppendixOnce(".json");
            var moldShape = Shape.TryGet(client, path).Clone();
            client.Tesselator.TesselateShape("framed-mold", moldShape, out var moldMesh,
                client.Tesselator.GetTextureSource(block), model.RotateXYZCopy);
            moldMesh.Translate(model.offsetX, model.offsetY, model.offsetZ);
            moldMesh.MatrixTransform(layout[i].Transform());
            result.AddMeshData(moldMesh);
        }
        return result;
    }

    // Refreshes the visible metal surfaces to reflect changes in fill and temperature.
    private void UpdateRenderers()
    {
        int i = 0;
        foreach (var placement in FrameMoldLayout.Arrange(Molds))
        {
            if (i >= renderers.Count) break;
            var renderer = renderers[i];
            var mold = Molds[i++];
            // Keep the metal surface 0.1 model units below the mold rim to avoid overlapping faces.
            renderer.Level = mold.FillLevel == 0 || mold.Shattered ? 0
                : placement.Y + (mold.IsIngot ? 0.3233333f + 1.8f * mold.FillLevel / mold.Capacity
                    : 0.2233333f + mold.Height * mold.FillLevel / mold.Capacity);
            renderer.stack = mold.MetalContent;
            renderer.Temperature = Math.Min(1300, mold.Temperature);
            renderer.TextureName = mold.MetalContent == null ? null! : new AssetLocation("game", "block/metal/ingot/" + mold.MetalContent.Collectible.LastCodePart() + ".png");
        }
    }

    // Adds the frame's mold geometry to the terrain mesh.
    public override bool OnTesselation(ITerrainMeshPool pool, ITesselatorAPI tesselator)
    {
        if (mesh != null)
        {
            float[] matrix = Mat4f.Create();
            Mat4f.Translate(matrix, matrix, 0.5f, 0, 0.5f);
            Mat4f.RotateY(matrix, matrix, MeshAngle);
            Mat4f.Translate(matrix, matrix, -0.5f, 0, -0.5f);
            pool.AddMeshData(mesh, matrix);
        }
        return true;
    }
    // Releases the renderers held by the frame.
    private void DisposeRenderers()
    {
        foreach (var renderer in renderers) renderer.Dispose();
        renderers.Clear();
    }

    // Disposes the frame renderers when the block is removed.
    public override void OnBlockRemoved()
    {
        DisposeRenderers();
        base.OnBlockRemoved();
    }

    // Disposes the frame renderers when the block entity unloads.
    public override void OnBlockUnloaded()
    {
        DisposeRenderers();
        base.OnBlockUnloaded();
    }
}
