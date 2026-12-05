using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using paxelvanilla.src.block;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

internal static class CastingChecks
{
    private static T Proxy<T>(System.Func<MethodInfo, object?[]?, object?> handler) where T : class
    {
        var proxy = DispatchProxy.Create<T, StubProxy>();
        ((StubProxy)(object)proxy).Handle = handler;
        return proxy;
    }

    public static void Run()
    {
        void Check(bool ok, string message) { if (!ok) throw new Exception(message); Console.WriteLine("PASS: " + message); }
        Type bridge = typeof(BlockEntityMoldFrame).Assembly.GetType("paxelvanilla.src.compat.XSkillsCastingCompatibility", true)!;
        MethodInfo Method(string name) => AccessTools.Method(bridge, name);
        var integration = new Harmony("paxel.tests.casting");
        var native = new Harmony("paxel.tests.nativecasting");
        MethodInfo pour = AccessTools.Method(typeof(BlockSmeltedContainer), "OnHeldInteractStep");
        MethodInfo postfix = AccessTools.Method(typeof(XSkills.BlockSmeltedContainerPatch), "OnHeldInteractStepPostfix");
        var logger = Proxy<ILogger>((method, args) => {
            if (method.Name.Contains("Warning")) throw new Exception("Casting installation warning: " + args![0]);
            return null;
        });
        BlockEntity? selected = null;
        EnumAppSide side = EnumAppSide.Server;
        int syncs = 0;
        var access = Proxy<IBlockAccessor>((method, _) => {
            if (method.Name == "MarkBlockEntityDirty") syncs++;
            return method.Name == "GetBlockEntity" ? selected : null;
        });
        var world = Proxy<IWorldAccessor>((method, _) => method.Name switch {
            "get_Side" => side, "get_BlockAccessor" => access, _ => null
        });
        var api = Proxy<ICoreAPI>((method, _) => method.Name switch {
            "get_Side" => side, "get_World" => world, _ => null
        });
        var entity = new EntityPlayer { World = world, Api = api };
        var selection = new BlockSelection { Position = new BlockPos(1, 2, 3) };
        var frame = new BlockEntityMoldFrame { Api = api, Pos = selection.Position };
        selected = frame;
        for (int i = 0; i < 4; i++)
        {
            var mold = new FrameMold { Mold = new ItemStack(new BlockToolMold { BlockId = i + 1,
                Code = new AssetLocation("paxelvanilla:toolmold-blue-fired-paxel"),
                Attributes = new JsonObject(JObject.Parse("{requiredUnits:300,fillHeight:2}")) }) };
            mold.Attach(api, frame.Pos);
            frame.Molds.Add(mold);
        }
        var filledCrucible = new BlockSmeltedContainer { BlockId = 10, Code = new AssetLocation("game:crucible-smelted") };
        var emptyCrucible = new Block { BlockId = 11, Code = new AssetLocation("game:crucible-empty") };
        var inventory = new InventoryGeneric(1, null!, null!);
        inventory.Api = api;
        ItemSlot slot = inventory[0];
        slot.Itemstack = new ItemStack(filledCrucible);
        object? Before()
        {
            object?[] args = { slot, entity, selection, null };
            Method("BeforePour").Invoke(null, args);
            return args[3];
        }
        void After(object? state) => Method("AfterPour").Invoke(null, new[] { slot, entity, selection, state });
        int received = 0, calls = 0;
        try
        {
            Method("Install").Invoke(null, new object[] { integration, logger });
            Check(Before() == null, "casting bridge respects xSkills' delayed or disabled native hook");
            native.Patch(pour, postfix: new HarmonyMethod(postfix));
            XSkills.BlockSmeltedContainerPatch.Apply = (mold, _, filled) => { received += filled; calls++; };
            var state = Before();
            Check(state != null, "server crucible pouring captures framed molds once the native hook is active");
            frame.Molds[0].FillLevel = 300; frame.Molds[1].FillLevel = 2;
            After(state);
            Check(received == 302 && calls == 2, "crossing mold boundaries awards each actual fill delta exactly once");
            state = Before(); After(state);
            Check(received == 302 && calls == 2, "no fill change produces no XP or bonus callback");
            frame.Molds[1].FillLevel = 298;
            state = Before();
            frame.Molds[1].FillLevel = 299;
            slot.Itemstack!.Attributes.SetInt("units", 0);
            slot.Itemstack.Attributes.SetLong("nowPouringEntityId", 123);
            ItemStack original = slot.Itemstack;
            slot.Itemstack = new ItemStack(emptyCrucible);
            XSkills.BlockSmeltedContainerPatch.Apply = (mold, activeSlot, filled) => {
                received += filled;
                mold.FillLevel += 2;
                int overflow = mold.FillLevel % mold.Block.Attributes["requiredUnits"].AsInt(100);
                mold.FillLevel -= overflow;
                activeSlot.Itemstack!.Attributes.SetInt("units", activeSlot.Itemstack.Attributes.GetInt("units") + overflow);
            };
            After(state);
            Check(frame.Molds[1].FillLevel == 300 && ReferenceEquals(slot.Itemstack, original)
                && original.Attributes.GetInt("units") == 1 && received == 303,
                "native Smelter bonus and last-pour overflow retain metal in the original filled crucible without bonus XP");
            Check(!original.Attributes.HasAttribute("nowPouringEntityId"), "a refunded crucible does not retain a stale pouring animation");
            frame.Molds[2].FillLevel = 20;
            state = Before(); frame.Molds[2].FillLevel++;
            slot.Itemstack!.Attributes.SetInt("units", 0);
            slot.Itemstack = new ItemStack(emptyCrucible);
            XSkills.BlockSmeltedContainerPatch.Apply = (_, _, _) => { };
            After(state);
            Check(slot.Itemstack.Block == emptyCrucible, "an exhausted crucible stays empty when xSkills refunds no metal");
            slot.Itemstack = new ItemStack(filledCrucible);
            side = EnumAppSide.Client;
            Check(Before() == null, "client prediction cannot duplicate casting XP or Smelter bonuses");
            side = EnumAppSide.Server;
            selected = frame.Molds[0];
            Check(Before() == null, "standalone molds remain on the unmodified native casting path");
            int normalCalls = 0;
            XSkills.BlockSmeltedContainerPatch.Apply = (mold, _, _) => { if (ReferenceEquals(mold, selected)) normalCalls++; };
            XSkills.BlockSmeltedContainerPatch.OnHeldInteractStepPostfix(slot, entity, selection, 299);
            Check(normalCalls == 1, "the patched xSkills lookup still resolves real standalone mold entities outside the frame scope");
            selected = frame;
            state = Before(); frame.Molds[2].FillLevel++;
            XSkills.BlockSmeltedContainerPatch.Apply = (_, _, _) => throw new InvalidOperationException("fixture failure");
            try { After(state); throw new Exception("Expected callback failure"); }
            catch (TargetInvocationException exception) when (exception.InnerException is InvalidOperationException) { }
            selected = frame.Molds[0];
            XSkills.BlockSmeltedContainerPatch.Apply = (_, _, _) => normalCalls++;
            XSkills.BlockSmeltedContainerPatch.OnHeldInteractStepPostfix(slot, entity, selection, 299);
            Check(normalCalls == 2, "callback exceptions restore casting scope before subsequent native mold use");
            Check(syncs > 0, "successful native casting updates mark the frame dirty for clients and persistence");
            selected = frame;
            frame.Molds.Clear();
            for (int i = 0; i < 6; i++)
            {
                var mold = new FrameMold { Mold = new ItemStack(new BlockToolMold { BlockId = i + 20,
                    Code = new AssetLocation("game:toolmold-blue-fired-axe"),
                    Variant = new(new Dictionary<string, string> { ["materialtype"] = "fired", ["tooltype"] = "axe" }),
                    Attributes = new JsonObject(JObject.Parse("{requiredUnits:100,fillHeight:1}")) }) };
                mold.Attach(api, frame.Pos); frame.Molds.Add(mold);
            }
            received = 0; calls = 0;
            XSkills.BlockSmeltedContainerPatch.Apply = (_, _, filled) => { received += filled; calls++; };
            state = Before(); frame.Molds[4].FillLevel = 100; frame.Molds[5].FillLevel = 50; After(state);
            Check(received == 150 && calls == 2, "xSkills casting accounting includes the fifth and sixth native mold slots without assuming Paxel capacity");
        }
        finally
        {
            integration.UnpatchAll(integration.Id);
            native.UnpatchAll(native.Id);
            Method("Clear").Invoke(null, null);
            XSkills.BlockSmeltedContainerPatch.Apply = null;
        }
        VerifyInstalledHook(bridge);
    }

    private static void VerifyInstalledHook(Type bridge)
    {
        string? skillsPath = Environment.GetEnvironmentVariable("PAXEL_XSKILLS_DLL");
        string? libPath = Environment.GetEnvironmentVariable("PAXEL_XLIB_DLL");
        if (skillsPath == null || libPath == null) return;
        Assembly.LoadFrom(libPath);
        var skills = Assembly.LoadFrom(skillsPath);
        MethodInfo target = skills.GetType("XSkills.BlockSmeltedContainerPatch", true)!
            .GetMethod("OnHeldInteractStepPostfix", BindingFlags.Public | BindingFlags.Static)!;
        var patcher = new Harmony("paxel.tests.installedcasting");
        try
        {
            patcher.Patch(target, transpiler: new HarmonyMethod(AccessTools.Method(bridge, "ResolveMold")));
            target.Invoke(null, new object?[] { null, null, null, 0 });
            Console.WriteLine("PASS: installed xSkills casting hook accepts the scoped mold lookup and preserves its null-input guard");
        }
        finally { patcher.UnpatchAll(patcher.Id); }
    }
}
