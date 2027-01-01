using System.IO.Compression;

namespace RyzenPboStudio;

internal static class UpdaterTests
{
    private static readonly Version Net8 = new(8, 0, 26);

    public static void Run()
    {
        PackageSelection();
        PackageRuntime();
    }

    private const string Prefix = "AMD-Ryzen-PBO-Studio-v9.9.9-";

    private static List<GhAsset> Zips(params string[] kinds) => kinds.Select(k => new GhAsset { Name = $"{Prefix}{k}.zip" }).ToList();

    private static string? Pick(string[] kinds, Version runtime, bool selfContained) =>
        Updater.SelectAsset(Zips(kinds), runtime, selfContained)?.Name[Prefix.Length..^4];

    private static void PackageSelection()
    {
        string[] net8 = ["lite", "net8contained", "net8patch-rt8.0.26", "update"];
        // GitHub does not guarantee the order of the assets.
        foreach (var kinds in new[] { net8, net8.Reverse().ToArray() })
        {
            Check.That(Pick(kinds, Net8, false) == "update", "lite install on a .NET 8 release");
            Check.That(Pick(kinds, Net8, true) == "net8patch-rt8.0.26", "bundled .NET 8 with the same runtime");
            Check.That(Pick(kinds, new Version(8, 0, 25), true) == "net8contained", "bundled .NET 8 with another runtime");
            Check.That(Updater.NewerRuntime(Zips(kinds), 8) == null, "a .NET 8 release installs in place");
        }
        Check.That(Pick(["full"], Net8, false) == "full" && Pick(["full"], Net8, true) == null
                   && Updater.NewerRuntime(Zips("full"), 8) == null, "releases before 3.0.3");

        Check.That(Updater.NewerRuntime(Zips("net10contained"), 8) == 10 && Updater.NewerRuntime(Zips("lite", "net10contained", "update"), 8) == 10,
                   "a .NET 10 release has to be downloaded again from .NET 8");
        Check.That(Updater.NewerRuntime(Zips("net10contained"), 10) == null, "a .NET 10 install does not ask for its own .NET version");
        Check.That(Updater.NewerRuntime(Zips("net8contained", "net10contained"), 8) == null, "a release that still has .NET 8 installs in place");
    }

    private static void PackageRuntime()
    {
        const string included = """{"runtimeOptions":{"includedFrameworks":[{"name":"Microsoft.NETCore.App","version":"10.0.3"}]}}""";
        string Needs(string version) =>
            """{"runtimeOptions":{"frameworks":[{"name":"Microsoft.NETCore.App","version":"VER"},{"name":"Microsoft.WindowsDesktop.App","version":"VER"}]}}"""
                .Replace("VER", version);
        Check.That(Updater.RequiredRuntime(included) == null && Updater.RequiredRuntime(Needs("10.0.0")) == new Version(10, 0, 0),
                   "package runtime requirement");

        string dir = Directory.CreateTempSubdirectory("rps-updater-").FullName;
        try
        {
            string exe = Path.GetFileName(Environment.ProcessPath!);
            // Extracts a package holding the executable and this runtimeconfig.json; null when it is accepted.
            string? Error(string? config)
            {
                string zip = Path.Combine(dir, "update.zip");
                File.Delete(zip);
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                {
                    archive.CreateEntry($"AMDRyzenPBOStudio/{exe}");
                    if (config != null)
                    {
                        using var writer = new StreamWriter(archive.CreateEntry($"AMDRyzenPBOStudio/{Path.ChangeExtension(exe, ".runtimeconfig.json")}").Open());
                        writer.Write(config);
                    }
                }
                try { return File.Exists(Path.Combine(Updater.ExtractAndVerify(zip), exe)) ? null : "no executable"; }
                catch (InvalidDataException e) { return e.Message; }
            }
            Check.That(Error(Needs($"{Environment.Version.Major}.0.0")) == null, "package for the installed .NET");
            Check.That(Error(included) == null, "package with the runtime");
            Check.That(Error(Needs("99.0.0"))?.Contains(".NET 99") == true, "package for a missing .NET is refused before installing");
            Check.That(Error(Needs($"{Environment.Version.Major}.99.0")) != null, "package for a newer minor version is refused");
            Check.That(Error(null) != null, "package without runtimeconfig.json is refused");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
