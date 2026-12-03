using System.Reflection;
using System.Runtime.InteropServices;

namespace LedNext.Tests;

/// <summary>
/// A test that needs an installed LaunchBox (its Core\Unbroken.LaunchBox.Plugins.dll). Looked for in
/// %LEDNEXT_LAUNCHBOX%, then D:\LaunchBox and C:\LaunchBox; without one the test is skipped, not failed.
/// </summary>
public sealed class LaunchBoxApiFactAttribute : FactAttribute
{
    public static string? Folder =>
        new[] { Environment.GetEnvironmentVariable("LEDNEXT_LAUNCHBOX"), @"D:\LaunchBox", @"C:\LaunchBox" }
            .FirstOrDefault(f => !string.IsNullOrWhiteSpace(f) && File.Exists(PluginsDll(f!)));

    public static string PluginsDll(string folder) => Path.Combine(folder, "Core", "Unbroken.LaunchBox.Plugins.dll");

    public LaunchBoxApiFactAttribute()
    {
        if (Folder is null) Skip = "Needs an installed LaunchBox (set LEDNEXT_LAUNCHBOX to its folder).";
    }
}

/// <summary>
/// The LED-Next plugin is built for .NET 8 against tools\LaunchBoxPluginStubs, a stand-in for LaunchBox's
/// Unbroken.LaunchBox.Plugins.dll, so it loads in LaunchBox 13 (.NET 9) and 14 (.NET 10). This checks the stand-in
/// against the installed LaunchBox's real DLL, read as metadata only (nothing of LaunchBox's runs).
/// </summary>
public class LaunchBoxApiTests
{
    /// <summary>
    /// Interfaces the plugin implements. LaunchBox's must have exactly these members: one the plugin lacks would stop
    /// LaunchBox from loading the plugin's class. For everything else the stand-in only needs a subset.
    /// </summary>
    private static readonly string[] Implemented =
    {
        "Unbroken.LaunchBox.Plugins.ISystemEventsPlugin",
        "Unbroken.LaunchBox.Plugins.IGameLaunchingPlugin",
        "Unbroken.LaunchBox.Plugins.IBigBoxThemeElementPlugin",
    };

    [LaunchBoxApiFact]
    public void StandInMatchesTheInstalledLaunchBox()
    {
        var realPath = LaunchBoxApiFactAttribute.PluginsDll(LaunchBoxApiFactAttribute.Folder!);
        var stubPath = typeof(Unbroken.LaunchBox.Plugins.ISystemEventsPlugin).Assembly.Location;
        var runtime = Directory.GetFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll");

        // LaunchBox ships its own .NET runtime in Core\; use it when there, so its System.Runtime resolves.
        var core = Path.GetDirectoryName(realPath)!;
        var coreDlls = Directory.GetFiles(core, "*.dll");
        bool ownRuntime = coreDlls.Any(p => Path.GetFileName(p).Equals("System.Runtime.dll", StringComparison.OrdinalIgnoreCase));
        using var realContext = new MetadataLoadContext(new PathAssemblyResolver(ownRuntime ? coreDlls : coreDlls.Concat(runtime)));
        using var stubContext = new MetadataLoadContext(new PathAssemblyResolver(runtime.Append(stubPath)));
        var real = realContext.LoadFromAssemblyPath(realPath);
        var stub = stubContext.LoadFromAssemblyPath(stubPath);

        var problems = new List<string>();
        var stubTypes = stub.GetExportedTypes();
        Assert.NotEmpty(stubTypes);
        foreach (var stubType in stubTypes)
        {
            var realType = real.GetType(stubType.FullName!);
            if (realType is null) { problems.Add($"{stubType.FullName}: not in LaunchBox"); continue; }
            var mine = Members(stubType);
            var theirs = Members(realType);
            problems.AddRange(mine.Except(theirs).Select(m => $"{stubType.FullName}: {m} is not in LaunchBox"));
            if (Implemented.Contains(stubType.FullName))
                problems.AddRange(theirs.Except(mine).Select(m => $"{stubType.FullName}: LaunchBox has {m}, which the stand-in (and the plugin) lack"));
        }
        foreach (var name in Implemented)
            Assert.Contains(stubTypes, t => t.FullName == name);

        var version = FileVersion(realPath);
        Assert.True(problems.Count == 0, $"Stand-in vs LaunchBox {version}:\n" + string.Join("\n", problems));
    }

    private static HashSet<string> Members(Type type) =>
        type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(Describe).OfType<string>().ToHashSet();

    private static string? Describe(MemberInfo member) => member switch
    {
        MethodInfo m => $"{m.ReturnType.FullName} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.FullName))})",
        FieldInfo f => $"field {f.FieldType.FullName} {f.Name}",
        EventInfo e => $"event {e.Name}",
        _ => null, // properties are checked through their get_/set_ methods; constructors don't matter here
    };

    private static string FileVersion(string path) =>
        System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileVersion ?? "?";
}
