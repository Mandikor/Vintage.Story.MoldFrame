using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using paxelvanilla.src.block;
using Vintagestory.GameContent;

namespace paxelvanilla.src.system;

/// <summary>Include the frame in the handbook's existing display-container row.</summary>
public sealed class MoldFrameHandbookSystem : ModSystem
{
    private const string HarmonyId = "paxelvanilla.handbook.moldframe";
    private Harmony? harmony;

    public override void StartClientSide(ICoreClientAPI api)
    {
        harmony = new Harmony(HarmonyId);
        try
        {
            harmony.Patch(AccessTools.Method(typeof(CollectibleBehaviorHandbookTextAndExtraInfo), "addStorableInfo"),
                transpiler: new HarmonyMethod(typeof(MoldFrameHandbookSystem), nameof(IncludeFrame)));
        }
        catch (Exception exception)
        {
            harmony.UnpatchAll(HarmonyId);
            harmony = null;
            api.Logger.Warning("Mold frame handbook integration unavailable: {0}", exception.Message);
        }
    }

    private static void AddFrame(List<ItemStack> containers, ItemStack mold, ItemStack[] allStacks)
    {
        if (BlockEntityMoldFrame.MoldHeight(mold.Block) == 0) return;
        foreach (var stack in allStacks.Where(s => s.Block is BlockMoldFrame))
            if (!containers.Any(s => s.Collectible.Code.Equals(stack.Collectible.Code))) containers.Add(stack);
    }

    private static IEnumerable<CodeInstruction> IncludeFrame(IEnumerable<CodeInstruction> instructions)
    {
        // The native method creates four lists: food, liquid, display, and animal
        // containers. Seed only its display list; native headings, icons, links,
        // existing containers, and duplicate handling remain in charge of the UI.
        ConstructorInfo constructor = typeof(List<ItemStack>).GetConstructor(Type.EmptyTypes)!;
        MethodInfo add = AccessTools.Method(typeof(MoldFrameHandbookSystem), nameof(AddFrame));
        int lists = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, constructor) && ++lists == 3)
            {
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Ldarg_S, (byte)4); // inspected item stack
                yield return new CodeInstruction(OpCodes.Ldarg_2);        // all handbook stacks
                yield return new CodeInstruction(OpCodes.Call, add);
            }
        }
        if (lists != 4) throw new InvalidOperationException("Unsupported handbook container list layout.");
    }

    public override void Dispose()
    {
        harmony?.UnpatchAll(HarmonyId);
        harmony = null;
        base.Dispose();
    }
}
