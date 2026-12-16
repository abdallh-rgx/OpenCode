using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using Newtonsoft.Json;

var gameDir = Path.GetFullPath("../OGPGM/extracted");
var outDir = Path.GetFullPath("../ExtractedOutput");
Directory.CreateDirectory(outDir);

var provider = new DefaultFileProvider(gameDir, SearchOption.AllDirectories, false, new VersionContainer(EGame.GAME_UE4_18));
provider.Initialize();
provider.Mount();

Console.WriteLine($"Total files indexed: {provider.Files.Count}");

var umapFiles = provider.Files.Values
    .Where(f => f.Name.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
    .Select(f => f.Path)
    .ToList();

File.WriteAllText(Path.Combine(outDir, "all_umaps.json"), JsonConvert.SerializeObject(umapFiles, Formatting.Indented));
Console.WriteLine($"Found {umapFiles.Count} .umap files.");

var mapObjects = new List<object>();
foreach (var file in provider.Files.Values)
{
    if (file.Path.Contains("Shooting_Range", StringComparison.OrdinalIgnoreCase) && 
        file.Name.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine($"Parsing map: {file.Path}");
        try
        {
            var pkg = provider.LoadPackage(file);
            foreach (var export in pkg.GetExports())
            {
                if (export.TryGetValue(out UStaticMesh? mesh, "StaticMesh") && mesh != null)
                {
                    export.TryGetValue(out object? loc, "RelativeLocation");
                    export.TryGetValue(out object? rot, "RelativeRotation");
                    export.TryGetValue(out object? scale, "RelativeScale3D");
                    mapObjects.Add(new { Map = file.Name, Mesh = mesh.GetPathName(), Location = loc, Rotation = rot, Scale = scale });
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error in {file.Name}: {ex.Message}");
        }
    }
}

File.WriteAllText(Path.Combine(outDir, "shooting_range_layout.json"), JsonConvert.SerializeObject(mapObjects, Formatting.Indented));
Console.WriteLine($"Extracted {mapObjects.Count} map placements.");
