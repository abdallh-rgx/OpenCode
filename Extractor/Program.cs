using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using Newtonsoft.Json;

var gameDir = Path.GetFullPath("../OGPGM/extracted");
var outDir = Path.GetFullPath("../ExtractedOutput");
Directory.CreateDirectory(outDir);

var provider = new DefaultFileProvider(gameDir, SearchOption.AllDirectories, true, new VersionContainer(EGame.GAME_UE4_18));
provider.Initialize();

Console.WriteLine($"Loaded {provider.Files.Count} files.");

var mapObjects = new List<object>();
foreach (var file in provider.Files.Values)
{
    if (file.Path.Contains("Maps/Shooting_Range") && file.Extension == "umap")
    {
        var pkg = provider.LoadPackage(file);
        foreach (var export in pkg.GetExports())
        {
            if (export.TryGetValue(out UStaticMesh? mesh, "StaticMesh") && mesh != null)
            {
                export.TryGetValue(out object? loc, "RelativeLocation");
                export.TryGetValue(out object? rot, "RelativeRotation");
                export.TryGetValue(out object? scale, "RelativeScale3D");
                mapObjects.Add(new { Mesh = mesh.GetPathName(), Location = loc, Rotation = rot, Scale = scale });
            }
        }
    }
}

File.WriteAllText(Path.Combine(outDir, "shooting_range_layout.json"), JsonConvert.SerializeObject(mapObjects, Formatting.Indented));
Console.WriteLine($"Extracted {mapObjects.Count} map placements.");
