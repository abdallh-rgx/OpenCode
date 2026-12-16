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

var erangelObjects = new List<object>();
var spawnPoints = new List<object>();
var uniqueMeshes = new HashSet<string>();

foreach (var file in provider.Files.Values)
{
    // استهداف خريطة Erangel (PUBG_Forest) وتجاهل ملفات الـ LOD و PVE المكررة
    if (file.Path.Contains("Maps/PUBG_Forest", StringComparison.OrdinalIgnoreCase) &&
        file.Name.EndsWith(".umap", StringComparison.OrdinalIgnoreCase) &&
        !file.Path.Contains("LOD", StringComparison.OrdinalIgnoreCase) &&
        !file.Path.Contains("PVE", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine($"Parsing Erangel tile: {file.Name}");
        try
        {
            var pkg = provider.LoadPackage(file);
            foreach (var export in pkg.GetExports())
            {
                // 1. استخراج المباني والأشجار والصخور
                if (export.ExportType.Contains("StaticMeshComponent", StringComparison.OrdinalIgnoreCase))
                {
                    if (export.TryGetValue(out FPackageIndex? meshIndex, "StaticMesh") && meshIndex != null)
                    {
                        var meshPath = meshIndex.ResolvedObject?.GetPathName() ?? "";
                        if (!string.IsNullOrEmpty(meshPath))
                        {
                            uniqueMeshes.Add(meshPath);
                            export.TryGetValue(out object? loc, "RelativeLocation");
                            export.TryGetValue(out object? rot, "RelativeRotation");
                            export.TryGetValue(out object? scale, "RelativeScale3D");

                            erangelObjects.Add(new
                            {
                                Tile = file.Name,
                                Type = export.ExportType,
                                Mesh = meshPath,
                                Location = loc,
                                Rotation = rot,
                                Scale = scale
                            });
                        }
                    }
                }
                // 2. استخراج نقاط ظهور المركبات والأسلحة (Spawners)
                else if (export.ExportType.StartsWith("BP_VH_", StringComparison.OrdinalIgnoreCase) ||
                         export.ExportType.Contains("Weapon", StringComparison.OrdinalIgnoreCase) ||
                         export.ExportType.Contains("Pickup", StringComparison.OrdinalIgnoreCase))
                {
                    export.TryGetValue(out object? loc, "RelativeLocation");
                    export.TryGetValue(out object? rot, "RelativeRotation");
                    spawnPoints.Add(new
                    {
                        Tile = file.Name,
                        Class = export.ExportType,
                        Name = export.Name,
                        Location = loc,
                        Rotation = rot
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Skipped {file.Name}: {ex.Message}");
        }
    }
}

File.WriteAllText(Path.Combine(outDir, "erangel_layout.json"), JsonConvert.SerializeObject(erangelObjects));
File.WriteAllText(Path.Combine(outDir, "erangel_spawns.json"), JsonConvert.SerializeObject(spawnPoints, Formatting.Indented));
File.WriteAllText(Path.Combine(outDir, "erangel_required_meshes.txt"), string.Join("\n", uniqueMeshes.OrderBy(x => x)));

Console.WriteLine($"Done! Meshes placed: {erangelObjects.Count}, Unique meshes: {uniqueMeshes.Count}, Spawns: {spawnPoints.Count}");
