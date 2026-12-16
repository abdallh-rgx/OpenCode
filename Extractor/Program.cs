using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.Objects.UObject;
using Newtonsoft.Json;

var gameDir = Path.GetFullPath("../OGPGM/extracted");
var outDir = Path.GetFullPath("../ExtractedOutput");
Directory.CreateDirectory(outDir);

var provider = new DefaultFileProvider(gameDir, SearchOption.AllDirectories, false, new VersionContainer(EGame.GAME_UE4_18));
provider.Initialize();
provider.Mount();

var mapObjects = new List<object>();
var debugLogs = new List<string>();

foreach (var file in provider.Files.Values)
{
    if (file.Path.Contains("Shooting_Range", StringComparison.OrdinalIgnoreCase) &&
        file.Name.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
    {
        debugLogs.Add($"=== Loading: {file.Path} ===");
        try
        {
            var pkg = provider.LoadPackage(file);
            var exports = pkg.GetExports().ToList();
            debugLogs.Add($"Exports count: {exports.Count}");

            foreach (var export in exports)
            {
                if (export.ExportType.Contains("StaticMeshComponent", StringComparison.OrdinalIgnoreCase))
                {
                    string meshPath = "Unknown";
                    if (export.TryGetValue(out FPackageIndex? meshIndex, "StaticMesh") && meshIndex != null)
                    {
                        meshPath = meshIndex.ResolvedObject?.GetPathName() ?? meshIndex.ToString();
                    }

                    export.TryGetValue(out object? loc, "RelativeLocation");
                    export.TryGetValue(out object? rot, "RelativeRotation");
                    export.TryGetValue(out object? scale, "RelativeScale3D");

                    mapObjects.Add(new
                    {
                        Map = file.Name,
                        Component = export.Name,
                        Mesh = meshPath,
                        Location = loc,
                        Rotation = rot,
                        Scale = scale
                    });
                }
            }
        }
        catch (Exception ex)
        {
            debugLogs.Add($"ERROR in {file.Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }
}

File.WriteAllText(Path.Combine(outDir, "debug_log.txt"), string.Join("\n", debugLogs));
File.WriteAllText(Path.Combine(outDir, "shooting_range_layout.json"), JsonConvert.SerializeObject(mapObjects, Formatting.Indented));
Console.WriteLine($"Extracted {mapObjects.Count} map placements.");
