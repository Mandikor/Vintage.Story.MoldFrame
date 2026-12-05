global using System.Collections.Generic;
global using Vintagestory.API.Client;
global using Vintagestory.API.Common;
using HarmonyLib;
using moldframe.src.block;
using moldframe.src.compat;
using Vintagestory.API.Server;

namespace moldframe.src;

public sealed class MoldFrameModSystem : ModSystem
{
    private const string HarmonyId = "moldframe.compat.xskills";
    private static readonly object interactionPatchLock = new();
    private static Harmony? interactionHarmony;
    private static ArdynCastingCompatibility? ardynCasting;
    private static int interactionPatchUsers;
    private Harmony? harmony;
    private CarryOnPlacementCompatibility? carryOnPlacement;
    private bool usesInteractionPatches;
    private bool usesLevelUp;

    // Registers frame types and installs the interaction patches shared by the client and server.
    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass("MoldFrame", typeof(BlockMoldFrame));
        api.RegisterBlockClass("MoldFrameCollisionTop", typeof(BlockMoldFrameCollisionTop));
        api.RegisterBlockEntityClass("MoldFrame", typeof(BlockEntityMoldFrame));
        lock (interactionPatchLock)
        {
            // The integrated client and server can share the same patched methods.
            if (interactionHarmony == null)
            {
                var patcher = new Harmony("moldframe.upper-selection");
                patcher.CreateClassProcessor(typeof(BlockMoldFrameCollisionTop)).Patch();
                patcher.CreateClassProcessor(typeof(FramePourInteraction)).Patch();
                interactionHarmony = patcher;
            }
            interactionPatchUsers++;
            usesInteractionPatches = true;
            if (ardynCasting == null && api.ModLoader.IsModEnabled("ardynleveling"))
            {
                ardynCasting = new ArdynCastingCompatibility();
                ardynCasting.Install(api.Logger);
            }
        }
    }

    // Installs the optional server-side adapters when the world enters the run phase.
    public override void StartServerSide(ICoreServerAPI api)
    {
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
        {
            if (api.ModLoader.IsModEnabled("carryon"))
            {
                carryOnPlacement = new CarryOnPlacementCompatibility();
                carryOnPlacement.Install(api);
            }
            if (api.ModLoader.IsModEnabled("levelup"))
            {
                LevelUpSmithingCompatibility.Install(api.Logger);
                usesLevelUp = true;
            }
            if (api.ModLoader.IsModEnabled("xskillsfork"))
            {
                harmony = new Harmony(HarmonyId);
                XSkillsCastingCompatibility.Install(harmony, api.Logger);
            }
        });
    }

    // Releases the mod's compatibility adapters and removes shared patches after the last user disconnects.
    public override void Dispose()
    {
        // Client and integrated server share the adapter's static state.
        if (harmony != null)
        {
            harmony.UnpatchAll(HarmonyId);
            XSkillsCastingCompatibility.Clear();
            harmony = null;
        }
        lock (interactionPatchLock)
        {
            if (usesInteractionPatches && --interactionPatchUsers == 0 && interactionHarmony != null)
            {
                interactionHarmony.UnpatchAll(interactionHarmony.Id);
                interactionHarmony = null;
                ardynCasting?.Dispose();
                ardynCasting = null;
            }
            usesInteractionPatches = false;
        }
        if (usesLevelUp) LevelUpSmithingCompatibility.Uninstall();
        carryOnPlacement?.Dispose();
        carryOnPlacement = null;
        base.Dispose();
    }
}
