using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using paxelvanilla.src.item;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

#nullable enable

namespace paxelvanilla.src.compat
{
    // Optional bridge: no compile-time dependency on either xSkills or xLib.
    internal static class XSkillsCompatibility
    {
        private const string HarmonyId = "paxelvanilla.compat.xskills";
        private static readonly object Gate = new();
        private static readonly FieldInfo ToolField = AccessTools.Field(typeof(CollectibleObject), nameof(CollectibleObject.Tool));
        private static readonly MethodInfo Resolver = AccessTools.Method(typeof(XSkillsCompatibility), nameof(ReadTool));
        private static Harmony? harmony;
        private static int users;
        private static volatile bool enabled;
        private static Action<CollectibleObject, Block, IWorldAccessor, Entity, ItemSlot>? treeDurability;

        [ThreadStatic]
        private static ToolContext? current;

        public static bool Acquire(ICoreAPI api)
        {
            if (!api.ModLoader.IsModEnabled("xlibfork") && !api.ModLoader.IsModEnabled("xskillsfork")) return false;

            lock (Gate)
            {
                if (users > 0)
                {
                    users++;
                    return true;
                }

                harmony = new Harmony(HarmonyId);
                try
                {
                    Install(harmony, api.Logger);
                    enabled = true;
                    users = 1;
                    return true;
                }
                catch (Exception exception)
                {
                    harmony.UnpatchAll(HarmonyId);
                    harmony = null;
                    treeDurability = null;
                    XSkillsCastingCompatibility.Clear();
                    api.Logger.Warning("Paxel xSkills compatibility could not be enabled: {0}", exception.Message);
                    return false;
                }
            }
        }

        public static void Release()
        {
            lock (Gate)
            {
                if (users == 0 || --users > 0) return;
                enabled = false;
                harmony?.UnpatchAll(HarmonyId);
                harmony = null;
                treeDurability = null;
                XSkillsCastingCompatibility.Clear();
                current = null;
            }
        }

        private static Type? FindType(string name)
        {
            // GetType(name) avoids enumerating unrelated types with optional dependencies.
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type? type = assembly.GetType(name, false);
                if (type != null) return type;
            }
            return null;
        }

        private static void Install(Harmony patcher, ILogger logger)
        {
            int patched = 0;
            foreach (var target in new[]
            {
                ("XLib.XEffects.BlockOnGettingBrokenPatch", "Prefix"),
                ("XLib.XEffects.XLibToolBehavior", "GetMiningSpeed"),
                ("XSkills.CollectingBehavior", "OnBlockBroken"),
                ("XSkills.XSkillsToolBehavior", "OnDamageItem")
            })
            {
                Type? type = FindType(target.Item1);
                if (type == null) continue;
                MethodInfo? method = AccessTools.DeclaredMethod(type, target.Item2);
                if (method == null)
                {
                    logger.Warning("Paxel xSkills compatibility: unsupported method {0}.{1}.", target.Item1, target.Item2);
                    continue;
                }

                try
                {
                    patcher.Patch(method, transpiler: new HarmonyMethod(typeof(XSkillsCompatibility), nameof(ReplaceToolReads)));
                    patched++;
                }
                catch (Exception exception)
                {
                    patcher.Unpatch(method, HarmonyPatchType.Transpiler, HarmonyId);
                    logger.Warning("Paxel xSkills compatibility skipped {0}.{1}: {2}", target.Item1, target.Item2, exception.Message);
                }
            }

            // Enter before xLib's normal-priority speed prefix; restore even on exceptions.
            MethodInfo breaking = AccessTools.Method(typeof(Block), nameof(Block.OnGettingBroken));
            patcher.Patch(breaking,
                prefix: new HarmonyMethod(typeof(XSkillsCompatibility), nameof(BeforeBlockBreaking)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(XSkillsCompatibility), nameof(AfterBlockBreaking)));

            BindTreeDurability();
            XSkillsCastingCompatibility.Install(patcher, logger);
            Type? pickaxeBehavior = FindType("XSkills.PickaxeBehavior");
            MethodInfo? nativeMode = pickaxeBehavior == null ? null : AccessTools.DeclaredMethod(pickaxeBehavior, "GetToolModeItem");
            if (nativeMode != null)
                patcher.Patch(nativeMode, prefix: new HarmonyMethod(typeof(XSkillsCompatibility), nameof(AllowNativePattern)));
            logger.Notification("Paxel xSkills compatibility enabled: {0} tool readers patched; tree durability hook: {1}.",
                patched, treeDurability != null ? "active" : "pending or unavailable");
        }

        private static void BindTreeDurability()
        {
            Type? collectiblePatch = FindType("XSkills.CollectibleObjectPatch");
            MethodInfo? durability = collectiblePatch?.GetMethod("Postfix", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(CollectibleObject), typeof(Block), typeof(IWorldAccessor), typeof(Entity), typeof(ItemSlot) }, null);
            MethodInfo brokenWith = AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.OnBlockBrokenWith));
            if (durability != null && Harmony.GetPatchInfo(brokenWith)?.Postfixes.Any(p => p.PatchMethod == durability) == true)
            {
                treeDurability = (Action<CollectibleObject, Block, IWorldAccessor, Entity, ItemSlot>)
                    durability.CreateDelegate(typeof(Action<CollectibleObject, Block, IWorldAccessor, Entity, ItemSlot>));
            }
        }

        private static IEnumerable<CodeInstruction> ReplaceToolReads(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            LocalBuilder? tool = null;
            int replaced = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (!Equals(instruction.operand, ToolField) ||
                    (instruction.opcode != OpCodes.Ldfld && instruction.opcode != OpCodes.Ldflda))
                {
                    yield return instruction;
                    continue;
                }

                replaced++;
                // Nullable<T>.Value/HasValue can use the address of the original field.
                // Give those calls a local copy of the contextual value instead.
                bool address = instruction.opcode == OpCodes.Ldflda;
                yield return new CodeInstruction(OpCodes.Call, Resolver).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
                if (address)
                {
                    tool ??= generator.DeclareLocal(typeof(EnumTool?));
                    yield return new CodeInstruction(OpCodes.Stloc, tool);
                    yield return new CodeInstruction(OpCodes.Ldloca, tool);
                }
            }
            if (replaced == 0) throw new InvalidOperationException("No supported Tool field reads found.");
        }

        private static EnumTool? ReadTool(CollectibleObject collectible)
        {
            return current != null && ReferenceEquals(current.Collectible, collectible)
                ? current.Tool
                : collectible.Tool;
        }

        private static bool AllowNativePattern(ItemSlot slot, ref SkillItem? __result)
        {
            if (slot?.Itemstack?.Collectible is not ItemPaxelMT) return true;
            __result = null;
            return false;
        }

        public static ToolContext? ForBlock(ItemSlot? slot, Block? block, IWorldAccessor? world, BlockPos? pos)
        {
            if (!enabled || slot?.Itemstack?.Collectible is not ItemPaxelMT paxel || block == null) return null;
            EnumBlockMaterial material = world != null && pos != null
                ? block.GetBlockMaterial(world.BlockAccessor, pos)
                : block.BlockMaterial;
            return new ToolContext(paxel, ItemPaxelMT.ToolForMaterial(material));
        }

        private static void BeforeBlockBreaking(Block __instance, IPlayer player, BlockSelection blockSel, ItemSlot itemslot,
            out ToolContext? __state)
        {
            __state = ForBlock(itemslot, __instance, player?.Entity?.World, blockSel?.Position);
        }

        private static Exception? AfterBlockBreaking(Exception? __exception, ToolContext? __state)
        {
            __state?.Dispose();
            return __exception;
        }

        public static void AfterTreeDamage(CollectibleObject collectible, Block block, IWorldAccessor world,
            Entity byEntity, ItemSlot slot, ItemStack damagedStack)
        {
            if (!enabled || !ReferenceEquals(slot.Itemstack, damagedStack)) return;
            // xSkills may install its server patches or receive its client skill
            // configuration after our startup phase. Bind only once its hook is active.
            if (treeDurability == null) BindTreeDurability();
            // Do not refund durability onto an automatically refilled replacement tool.
            treeDurability?.Invoke(collectible, block, world, byEntity, slot);
        }

        internal sealed class ToolContext : IDisposable
        {
            internal readonly CollectibleObject Collectible;
            internal readonly EnumTool Tool;
            private readonly ToolContext? previous;
            private bool disposed;

            internal ToolContext(CollectibleObject collectible, EnumTool tool)
            {
                Collectible = collectible;
                Tool = tool;
                previous = current;
                current = this;
            }

            public void Dispose()
            {
                if (disposed) return;
                current = previous;
                disposed = true;
            }
        }
    }

    public sealed class XSkillsCompatibilitySystem : ModSystem
    {
        private bool acquired;

        // xSkills Fork initializes at 0.25; keep Core's early config startup unchanged.
        public override double ExecuteOrder() => 0.3;

        public override void StartClientSide(ICoreClientAPI api) => acquired = XSkillsCompatibility.Acquire(api);

        public override void StartServerSide(ICoreServerAPI api) => acquired = XSkillsCompatibility.Acquire(api);

        public override void Dispose()
        {
            if (acquired)
            {
                XSkillsCompatibility.Release();
                acquired = false;
            }
            base.Dispose();
        }
    }
}
