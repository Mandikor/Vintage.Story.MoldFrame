using System;
using Vintagestory.API.MathTools;

namespace moldframe.src.block;

internal static class FrameMoldLayout
{
    internal const int IngotHeight = 3;
    internal const int IngotsPerLayer = 4;

    // The vanilla 5 by 9 voxel shapes fit in a pinwheel within the 14 by 14 opening.
    // Each entry transforms the same vanilla model from its original coordinates.
    internal readonly record struct Placement(float Y, int IngotSlot)
    {
        private int Turns => Math.Max(0, IngotSlot);
        private const float IngotShiftX = -5f / 16;
        private const float IngotShiftZ = -3f / 16;

        internal float[] Transform()
        {
            var matrix = Mat4f.Create();
            Mat4f.Translate(matrix, matrix, 0.5f, Y / 16, 0.5f);
            Mat4f.RotateY(matrix, matrix, Turns * GameMath.PIHALF);
            Mat4f.Translate(matrix, matrix, -0.5f, 0, -0.5f);
            if (IngotSlot >= 0) Mat4f.Translate(matrix, matrix, IngotShiftX, 0, IngotShiftZ);
            return matrix;
        }

        internal Cuboidf Selection(int height, float angle)
        {
            if (IngotSlot < 0) return new Cuboidf(1f / 16, Y / 16, 1f / 16, 15f / 16, (Y + height) / 16, 15f / 16);
            var matrix = Mat4f.Create();
            Mat4f.Translate(matrix, matrix, 0.5f, 0, 0.5f);
            Mat4f.RotateY(matrix, matrix, angle);
            Mat4f.Translate(matrix, matrix, -0.5f, 0, -0.5f);
            var local = Transform();
            Mat4f.Mul(matrix, matrix, local);
            return Bounds(matrix, 6, 4, 11, 13, height);
        }

        internal Cuboidf MetalQuad()
        {
            var bounds = Bounds(Transform(), 7, 5, 10, 12, 0);
            // ToolMoldRenderer measures the quad from the far corner.
            return new Cuboidf(16 - 16 * bounds.X2, 0, 16 - 16 * bounds.Z2,
                16 - 16 * bounds.X1, 0, 16 - 16 * bounds.Z1);
        }

        private static Cuboidf Bounds(float[] matrix, int x1, int z1, int x2, int z2, int height)
        {
            var a = Mat4f.MulWithVec4(matrix, x1 / 16f, 0, z1 / 16f, 1);
            var b = Mat4f.MulWithVec4(matrix, x2 / 16f, height / 16f, z2 / 16f, 1);
            return new Cuboidf(Math.Min(a[0], b[0]), a[1], Math.Min(a[2], b[2]),
                Math.Max(a[0], b[0]), b[1], Math.Max(a[2], b[2]));
        }
    }

    internal static IEnumerable<Placement> Arrange(List<FrameMold> molds)
    {
        float y = BlockEntityMoldFrame.StackBase;
        int ingots = 0;
        foreach (var mold in molds)
        {
            if (mold.IsIngot)
            {
                yield return new Placement(y, ingots++);
                if (ingots < IngotsPerLayer) continue;
                ingots = 0;
                y += IngotHeight;
            }
            else
            {
                if (ingots > 0) y += IngotHeight;
                ingots = 0;
                yield return new Placement(y, -1);
                y += mold.StackHeight;
            }
        }
    }
}
