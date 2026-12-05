using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using moldframe.src.block;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace moldframe.src.compat;

/// <summary>Run xSkills' own casting rules once per mold that actually received metal.</summary>
internal static class XSkillsCastingCompatibility
{
    private static readonly MethodInfo Pour = AccessTools.Method(typeof(BlockSmeltedContainer), "OnHeldInteractStep");
    private static Action<ItemSlot, EntityAgent, BlockSelection, int>? applyCasting;
    private static MethodInfo? nativePostfix;
    private static System.Func<IBlockAccessor, BlockPos, BlockEntity?>? previousLookup;
    [ThreadStatic] private static FrameMold? castingMold;

    // Resets the xSkills callback and scoped mold lookup.
    internal static void Clear()
    {
        applyCasting = null;
        nativePostfix = null;
        castingMold = null;
        previousLookup = null;
    }

    // Connects xSkills' native casting callback to actual fill changes in the frame.
    internal static void Install(Harmony patcher, ILogger logger)
    {
        Type? type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("XSkills.BlockSmeltedContainerPatch", false)).FirstOrDefault(t => t != null);
        if (type == null) return;
        MethodInfo? method = type.GetMethod("OnHeldInteractStepPostfix", BindingFlags.Static | BindingFlags.Public,
            null, new[] { typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(int) }, null);
        if (method == null)
        {
            logger.Warning("Mold Frame xSkills casting compatibility: unsupported crucible postfix.");
            return;
        }
        try
        {
            // The override is scoped to our direct call. All normal xSkills calls still
            // resolve the real world block entity, including standalone Paxel molds.
            patcher.Patch(method, transpiler: new HarmonyMethod(typeof(XSkillsCastingCompatibility), nameof(ResolveMold)) { priority = Priority.Last });
            applyCasting = method.CreateDelegate<Action<ItemSlot, EntityAgent, BlockSelection, int>>();
            nativePostfix = method;
            patcher.Patch(Pour,
                prefix: new HarmonyMethod(typeof(XSkillsCastingCompatibility), nameof(BeforePour)),
                postfix: new HarmonyMethod(typeof(XSkillsCastingCompatibility), nameof(AfterPour)) { priority = Priority.Last });
            logger.Notification("Mold Frame xSkills casting compatibility enabled for mold frames.");
        }
        catch (Exception exception)
        {
            patcher.Unpatch(method, HarmonyPatchType.Transpiler, patcher.Id);
            patcher.Unpatch(Pour, HarmonyPatchType.All, patcher.Id);
            Clear();
            logger.Warning("Mold Frame xSkills casting compatibility unavailable: {0}", exception.Message);
        }
    }

    // Replaces the xSkills mold lookup while preserving the legacy Paxel lookup if present.
    private static IEnumerable<CodeInstruction> ResolveMold(IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo lookup = typeof(IBlockAccessor).GetMethods().Single(m => m.Name == nameof(IBlockAccessor.GetBlockEntity)
            && !m.IsGenericMethod && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(BlockPos) }));
        MethodInfo resolve = AccessTools.Method(typeof(XSkillsCastingCompatibility), nameof(GetCastingMold));
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            // Run after the original Paxel bridge and preserve its scoped lookup.
            bool paxelLookup = instruction.operand is MethodInfo candidate
                && candidate.Name == "GetCastingMold"
                && candidate.DeclaringType?.FullName == "paxelvanilla.src.compat.XSkillsCastingCompatibility";
            if (instruction.Calls(lookup) || paxelLookup)
            {
                previousLookup = paxelLookup
                    ? ((MethodInfo)instruction.operand).CreateDelegate<System.Func<IBlockAccessor, BlockPos, BlockEntity?>>() : null;
                replaced++;
                yield return new CodeInstruction(OpCodes.Call, resolve).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
            }
            else yield return instruction;
        }
        if (replaced != 1) throw new InvalidOperationException("Unsupported xSkills casting block lookup.");
    }

    // Returns the current framed mold for a scoped callback or resolves the original world entity.
    private static BlockEntity? GetCastingMold(IBlockAccessor accessor, BlockPos pos)
        => castingMold != null && castingMold.Pos.Equals(pos) ? castingMold
            : previousLookup != null ? previousLookup(accessor, pos) : accessor.GetBlockEntity(pos);

    // Captures the crucible and initial frame fill levels when xSkills casting is active on the server.
    private static void BeforePour(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, out PourState? __state)
    {
        __state = null;
        if (applyCasting == null || byEntity?.World?.Side != EnumAppSide.Server || blockSel == null
            || slot?.Itemstack?.Block is not BlockSmeltedContainer
            || byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is not BlockEntityMoldFrame frame) return;
        // xSkills installs its server hooks later than our startup phase. Respect
        // its own patch activation rather than granting XP when that hook is absent.
        if (Harmony.GetPatchInfo(Pour)?.Postfixes.Any(p => p.PatchMethod == nativePostfix) != true) return;
        __state = new PourState(frame, slot.Itemstack);
    }

    // Runs xSkills for each mold that gained metal and preserves any refunded metal in the crucible.
    private static void AfterPour(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, PourState? __state)
    {
        if (__state == null || applyCasting == null) return;
        FrameMold? previous = castingMold;
        ItemStack? emptiedCrucible = null;
        bool changed = false;
        try
        {
            foreach (var entry in __state.Molds)
            {
                if (!__state.Frame.Molds.Contains(entry.Mold) || entry.Mold.FillLevel <= entry.Fill) continue;
                // The last pour can replace the filled crucible with an empty one
                // before postfixes run. Native Smelter refunds must go back into
                // the original filled crucible, never into an empty crucible item.
                if (!ReferenceEquals(slot.Itemstack, __state.Crucible))
                {
                    emptiedCrucible = slot.Itemstack;
                    slot.Itemstack = __state.Crucible;
                }
                castingMold = entry.Mold;
                changed = true;
                applyCasting(slot, byEntity, blockSel, entry.Fill);
            }
        }
        finally
        {
            castingMold = previous;
            if (emptiedCrucible != null)
            {
                __state.Crucible.Attributes.RemoveAttribute("nowPouringEntityId");
                slot.Itemstack = __state.Crucible.Attributes.GetInt("units") > 0 ? __state.Crucible : emptiedCrucible;
                slot.MarkDirty();
            }
            if (changed) __state.Frame.MarkDirty(true);
        }
    }

    private sealed class PourState
    {
        internal readonly BlockEntityMoldFrame Frame;
        internal readonly ItemStack Crucible;
        internal readonly (FrameMold Mold, int Fill)[] Molds;
        // Captures the frame, original crucible and fill level of each mold before pouring.
        internal PourState(BlockEntityMoldFrame frame, ItemStack crucible)
        {
            Frame = frame;
            Crucible = crucible;
            Molds = frame.Molds.Select(m => (m, m.FillLevel)).ToArray();
        }
    }
}
