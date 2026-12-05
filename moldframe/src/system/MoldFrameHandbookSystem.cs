using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using moldframe.src.block;
using Vintagestory.GameContent;

namespace moldframe.src.system;

/// <summary>Include the frame in the handbook's existing display-container row.</summary>
public sealed class MoldFrameHandbookSystem : ModSystem
{
    private const string HarmonyId = "moldframe.handbook";
    private Harmony? harmony;

    // Installs the client patch that includes Mold Frame in the handbook's container links.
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

    // Adds the available frame variants to the handbook entry for an eligible mold.
    private static void AddFrame(List<ItemStack> containers, ItemStack mold, ItemStack[] allStacks, ICoreClientAPI api)
    {
        if (BlockEntityMoldFrame.MoldHeight(mold.Block, api) == 0) return;
        foreach (var stack in allStacks.Where(s => s.Block is BlockMoldFrame))
            if (!containers.Any(s => s.Collectible.Code.Equals(stack.Collectible.Code))) containers.Add(stack);
    }

    // Inserts the call that adds the frame to the native handbook container list.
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
                yield return new CodeInstruction(OpCodes.Ldarg_1);        // client API
                yield return new CodeInstruction(OpCodes.Call, add);
            }
        }
        if (lists != 4) throw new InvalidOperationException("Unsupported handbook container list layout.");
    }

    // Removes the handbook integration when the mod system shuts down.
    public override void Dispose()
    {
        harmony?.UnpatchAll(HarmonyId);
        harmony = null;
        base.Dispose();
    }
}
