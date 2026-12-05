using System.Reflection;
using System.Runtime.Loader;

AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    string game = Environment.GetEnvironmentVariable("VINTAGE_STORY")!;
    string? path = new[] { game, Path.Combine(game, "Lib"), Path.Combine(game, "Mods") }
        .Select(dir => Path.Combine(dir, name.Name + ".dll")).FirstOrDefault(File.Exists);
    return path == null ? null : context.LoadFromAssemblyPath(path);
};
MoldFrameChecks.Run();
MixedMoldChecks.Run();
CastingChecks.Run();
CoexistenceChecks.Run();
AssetChecks.Run();
FrameGuiChecks.Run();
FrameTooltipChecks.Run();
MoldSelectionChecks.Run();
Console.WriteLine("All standalone frame checks passed.");

public class StubProxy : DispatchProxy
{
    public System.Func<MethodInfo, object?[]?, object?> Handle = (_, _) => null;
    // Forwards a proxy method call to the handler configured by the test.
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Handle(targetMethod!, args);
}
