using System.Linq;

namespace moldframe.src.block;

public partial class BlockMoldFrame
{
    private const int MaxItemMeshes = 64;
    private readonly Dictionary<string, MultiTextureMeshRef> itemMeshes = new();
    private readonly Queue<string> itemMeshOrder = new();

    // Builds or reuses the visible contents mesh for the frame's item render target.
    public override void OnBeforeRender(ICoreClientAPI client, ItemStack stack,
        EnumItemRenderTarget target, ref ItemRenderInfo renderInfo)
    {
        base.OnBeforeRender(client, stack, target, ref renderInfo);
        if (BlockEntityMoldFrame.GetPackedContents(stack) is not { } saved) return;

        var contents = ReadPackedFrame(client, client.World, saved);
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

    // Disposes cached item meshes when the frame block unloads.
    public override void OnUnloaded(ICoreAPI api)
    {
        foreach (var mesh in itemMeshes.Values) mesh.Dispose();
        itemMeshes.Clear();
        itemMeshOrder.Clear();
        base.OnUnloaded(api);
    }
}
