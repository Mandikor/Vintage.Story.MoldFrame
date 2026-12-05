using System.Linq;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace paxelvanilla.src.block;

public partial class BlockMoldFrame
{
    private const int MaxItemMeshes = 64;
    private readonly Dictionary<string, MultiTextureMeshRef> itemMeshes = new();
    private readonly Queue<string> itemMeshOrder = new();

    public override void OnBeforeRender(ICoreClientAPI client, ItemStack stack,
        EnumItemRenderTarget target, ref ItemRenderInfo renderInfo)
    {
        base.OnBeforeRender(client, stack, target, ref renderInfo);
        if ((target != EnumItemRenderTarget.Gui && target != EnumItemRenderTarget.Ground) || stack.Attributes["paxelMolds"] is not ITreeAttribute saved) return;

        // Loading a copy keeps item contents and temperature data untouched by rendering.
        var contents = new BlockEntityMoldFrame { Api = client, Block = this, Pos = new BlockPos(0, 0, 0) };
        contents.ReadContents((ITreeAttribute)saved.Clone(), client.World);
        if (contents.Count == 0) return;

        // Only visible geometry matters: metal, temperature, and placement angle do not affect the item mesh.
        string key = string.Join(",", contents.Molds.Select(m => m.Mold.Collectible.Code.ToString()));
        if (!itemMeshes.TryGetValue(key, out var mesh))
        {
            mesh = client.Render.UploadMultiTextureMesh(BlockEntityMoldFrame.CreateContentsMesh(client, this, contents.Molds));
            if (itemMeshes.Count >= MaxItemMeshes)
            {
                string oldest = itemMeshOrder.Dequeue();
                itemMeshes[oldest].Dispose();
                itemMeshes.Remove(oldest);
            }
            itemMeshes.Add(key, mesh);
            itemMeshOrder.Enqueue(key);
        }
        renderInfo.ModelRef = mesh;
    }

    public override void OnUnloaded(ICoreAPI api)
    {
        foreach (var mesh in itemMeshes.Values) mesh.Dispose();
        itemMeshes.Clear();
        itemMeshOrder.Clear();
        base.OnUnloaded(api);
    }
}
