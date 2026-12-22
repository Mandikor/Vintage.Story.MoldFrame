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

/// <summary>Runs each installed skill fork's casting rules once per mold that received metal.</summary>
internal static class XSkillsCastingCompatibility
{
    private static readonly MethodInfo Pour = AccessTools.Method(typeof(BlockSmeltedContainer), "OnHeldInteractStep");
    private static readonly Dictionary<MethodInfo, Action<ItemSlot, EntityAgent, BlockSelection, int>> CastingHooks = new();
    private static System.Func<IBlockAccessor, BlockPos, BlockEntity?>? previousLookup;
    [ThreadStatic] private static FrameMold? castingMold;

    // Resets the xSkills callback and scoped mold lookup.
    internal static void Clear()
    {
        CastingHooks.Clear();
        castingMold = null;
        previousLookup = null;
    }

    // Connects xSkills' native casting callback to actual fill changes in the frame.
    internal static void Install(Harmony patcher, ILogger logger)
        => InstallFork(patcher, logger, "xSkills", "XSkills.BlockSmeltedContainerPatch", nameof(ResolveMold));

    // Connects Null Skills' XP and Smelter callback to the shared frame pour.
    internal static void InstallNullSkills(Harmony patcher, ILogger logger)
        => InstallFork(patcher, logger, "Null Skills", "NullSkills.Skills.BlockSmeltedContainerPatch", nameof(ResolveNullSkillsMold));

    // Installs the scoped lookup and registers the shared pour hooks once.
    private static void InstallFork(Harmony patcher, ILogger logger, string name, string typeName, string resolver)
    {
        Type? type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType(typeName, false)).FirstOrDefault(t => t != null);
        MethodInfo? method = type?.GetMethod("OnHeldInteractStepPostfix", BindingFlags.Static | BindingFlags.Public,
            null, new[] { typeof(ItemSlot), typeof(EntityAgent), typeof(BlockSelection), typeof(int) }, null);
        if (method == null)
        {
            logger.Warning("Mold Frame {0} casting compatibility: unsupported crucible postfix.", name);
            return;
        }
        if (CastingHooks.ContainsKey(method)) return;
        try
        {
            patcher.Patch(method, transpiler: new HarmonyMethod(typeof(XSkillsCastingCompatibility), resolver) { priority = Priority.Last });
            var callback = method.CreateDelegate<Action<ItemSlot, EntityAgent, BlockSelection, int>>();
            if (CastingHooks.Count == 0)
                patcher.Patch(Pour,
                    prefix: new HarmonyMethod(typeof(XSkillsCastingCompatibility), nameof(BeforePour)),
                    postfix: new HarmonyMethod(typeof(XSkillsCastingCompatibility), nameof(AfterPour)) { priority = Priority.Last });
            CastingHooks.Add(method, callback);
            logger.Notification("Mold Frame {0} casting compatibility enabled for mold frames.", name);
        }
        catch (Exception exception)
        {
            patcher.Unpatch(method, HarmonyPatchType.Transpiler, patcher.Id);
            if (CastingHooks.Count == 0) patcher.Unpatch(Pour, HarmonyPatchType.All, patcher.Id);
            logger.Warning("Mold Frame {0} casting compatibility unavailable: {1}", name, exception.Message);
        }
    }

    // Replaces the xSkills mold lookup while preserving the legacy Paxel lookup if present.
    private static IEnumerable<CodeInstruction> ResolveMold(IEnumerable<CodeInstruction> instructions)
        => ReplaceMoldLookup(instructions, nameof(GetCastingMold), preserveLegacyLookup: true);

    // Replaces only the native lookup in Null Skills' casting callback.
    private static IEnumerable<CodeInstruction> ResolveNullSkillsMold(IEnumerable<CodeInstruction> instructions)
        => ReplaceMoldLookup(instructions, nameof(GetNullSkillsCastingMold), preserveLegacyLookup: false);

    // Validates that exactly one world lookup is redirected to the scoped mold.
    private static IEnumerable<CodeInstruction> ReplaceMoldLookup(IEnumerable<CodeInstruction> instructions,
        string resolver, bool preserveLegacyLookup)
    {
        MethodInfo lookup = typeof(IBlockAccessor).GetMethods().Single(m => m.Name == nameof(IBlockAccessor.GetBlockEntity)
            && !m.IsGenericMethod && m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(BlockPos) }));
        MethodInfo resolve = AccessTools.Method(typeof(XSkillsCastingCompatibility), resolver);
        int replaced = 0;
        foreach (var instruction in instructions)
        {
            // Run after the original Paxel bridge and preserve its scoped lookup.
            bool paxelLookup = preserveLegacyLookup && instruction.operand is MethodInfo candidate
                && candidate.Name == "GetCastingMold"
                && candidate.DeclaringType?.FullName == "paxelvanilla.src.compat.XSkillsCastingCompatibility";
            if (instruction.Calls(lookup) || paxelLookup)
            {
                if (preserveLegacyLookup)
                    previousLookup = paxelLookup
                        ? ((MethodInfo)instruction.operand).CreateDelegate<System.Func<IBlockAccessor, BlockPos, BlockEntity?>>() : null;
                replaced++;
                yield return new CodeInstruction(OpCodes.Call, resolve).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
            }
            else yield return instruction;
        }
        if (replaced != 1) throw new InvalidOperationException("Unsupported casting block lookup.");
    }

    // Returns the current framed mold for a scoped callback or resolves the original world entity.
    private static BlockEntity? GetCastingMold(IBlockAccessor accessor, BlockPos pos)
        => castingMold != null && castingMold.Pos.Equals(pos) ? castingMold
            : previousLookup != null ? previousLookup(accessor, pos) : accessor.GetBlockEntity(pos);

    // Leaves standalone Null Skills casting on the native world lookup.
    private static BlockEntity? GetNullSkillsCastingMold(IBlockAccessor accessor, BlockPos pos)
        => castingMold != null && castingMold.Pos.Equals(pos) ? castingMold : accessor.GetBlockEntity(pos);

    // Captures the crucible and initial frame fill levels when xSkills casting is active on the server.
    private static void BeforePour(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, out PourState? __state)
    {
        __state = null;
        if (CastingHooks.Count == 0 || byEntity?.World?.Side != EnumAppSide.Server || blockSel == null
            || slot?.Itemstack?.Block is not BlockSmeltedContainer
            || byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is not BlockEntityMoldFrame frame) return;
        var patches = Harmony.GetPatchInfo(Pour)?.Postfixes;
        if (patches == null) return;
        var active = CastingHooks.Where(hook => patches.Any(p => p.PatchMethod == hook.Key))
            .Select(hook => hook.Value).ToArray();
        if (active.Length > 0) __state = new PourState(frame, slot.Itemstack, active);
    }

    // Runs the active callbacks for each filled mold and preserves refunds in the crucible.
    private static void AfterPour(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, PourState? __state)
    {
        if (__state == null) return;
        FrameMold? previous = castingMold;
        ItemStack? emptiedCrucible = null;
        bool changed = false;
        try
        {
            foreach (var entry in __state.Molds)
            {
                int transferred = entry.Mold.FillLevel - entry.Fill;
                if (!__state.Frame.Molds.Contains(entry.Mold) || transferred <= 0) continue;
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
                foreach (var applyCasting in __state.Callbacks)
                {
                    // A previous callback may add bonus metal. Each fork sees the original transfer.
                    applyCasting(slot, byEntity, blockSel, entry.Mold.FillLevel - transferred);
                }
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
        internal readonly Action<ItemSlot, EntityAgent, BlockSelection, int>[] Callbacks;
        // Captures the frame, original crucible and fill level of each mold before pouring.
        internal PourState(BlockEntityMoldFrame frame, ItemStack crucible,
            Action<ItemSlot, EntityAgent, BlockSelection, int>[] callbacks)
        {
            Frame = frame;
            Crucible = crucible;
            Molds = frame.Molds.Where(m => !m.IsIngot).Select(m => (m, m.FillLevel)).ToArray();
            Callbacks = callbacks;
        }
    }
}
