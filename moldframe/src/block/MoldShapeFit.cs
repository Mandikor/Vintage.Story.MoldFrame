using System;
using System.Runtime.CompilerServices;
using Vintagestory.API.MathTools;

namespace moldframe.src.block;

/// <summary>Measures visible geometry when a tool mold uses a full-block collision footprint.</summary>
internal static class MoldShapeFit
{
    // Stores the measured height for reuse by subsequent fit checks.
    private sealed record Measurement(int Height);
    private static readonly ConditionalWeakTable<Block, Measurement> heights = new();

    // Returns the cached visible height of a mold that needs a shape-based fit check.
    internal static int Height(Block block, ICoreAPI? api)
    {
        if (heights.TryGetValue(block, out var known)) return known.Height;
        if (api?.Assets == null) return 0;
        return heights.GetValue(block, mold => new Measurement(Measure(mold.Shape, api))).Height;
    }

    // Loads the mold shape and measures how many whole voxels it occupies.
    private static int Measure(CompositeShape? model, ICoreAPI api)
    {
        // Quarter turns around the center preserve the square opening.
        if (model?.Base == null || model.rotateX != 0 || model.rotateZ != 0 || model.rotateY % 90 != 0
            || model.offsetX != 0 || model.offsetY != 0 || model.offsetZ != 0)
            return 0;

        var path = model.Base.Clone().WithPathPrefixOnce("shapes/").WithPathAppendixOnce(".json");
        var shape = Shape.TryGet(api, path);
        if (shape?.Elements is not { } elements) return 0;

        float highest = 0;
        return Fits(elements, Mat4f.Create(), ref highest) ? BlockEntityMoldFrame.WholeVoxelHeight(highest) : 0;
    }

    // Walks the transformed shape elements, rejecting overhang and tracking the highest point.
    private static bool Fits(ShapeElement[] elements, float[] parent, ref float highest)
    {
        const float inset = 1f / 16;
        const float tolerance = 0.00001f;
        foreach (var element in elements)
        {
            if (!string.IsNullOrEmpty(element.StepParentName)
                || element.From is not { Length: 3 } from || element.To is not { Length: 3 } to)
                return false;
            var transform = element.GetLocalTransformMatrix(0);
            Mat4f.Mul(transform, parent, transform);
            if (element.HasFaces())
            {
                float width = (float)(to[0] - from[0]) / 16;
                float height = (float)(to[1] - from[1]) / 16;
                float depth = (float)(to[2] - from[2]) / 16;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = Mat4f.MulWithVec4(transform,
                        (corner & 1) == 0 ? 0 : width,
                        (corner & 2) == 0 ? 0 : height,
                        (corner & 4) == 0 ? 0 : depth, 1);
                    if (point[0] < inset - tolerance || point[0] > 1 - inset + tolerance
                        || point[2] < inset - tolerance || point[2] > 1 - inset + tolerance
                        || point[1] < -tolerance)
                        return false;
                    highest = Math.Max(highest, point[1]);
                }
            }
            if (element.Children != null && !Fits(element.Children, transform, ref highest)) return false;
        }
        return true;
    }
}
