using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Texture;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse_Conversion;
using CUE4Parse_Conversion.Meshes;
using CUE4Parse_Conversion.Textures;
using SkiaSharp;
using Newtonsoft.Json;

var gameDir = Path.GetFullPath("../OGPGM/extracted");
var outDir = Path.GetFullPath("../ExtractedOutput");
var meshesDir = Path.Combine(outDir, "Meshes");
Directory.CreateDirectory(meshesDir);

var provider = new DefaultFileProvider(gameDir, SearchOption.AllDirectories, false, new VersionContainer(EGame.GAME_UE4_18));
provider.Initialize();
provider.Mount();

var erangelObjects = new List<object>();
var uniqueMeshPaths = new HashSet<string>();

foreach (var file in provider.Files.Values)
{
    if (file.Path.Contains("Maps/PUBG_Forest", StringComparison.OrdinalIgnoreCase) &&
        file.Name.EndsWith(".umap", StringComparison.OrdinalIgnoreCase) &&
        !file.Path.Contains("LOD", StringComparison.OrdinalIgnoreCase) &&
        !file.Path.Contains("PVE", StringComparison.OrdinalIgnoreCase))
    {
        try
        {
            var pkg = provider.LoadPackage(file);
            foreach (var export in pkg.GetExports())
            {
                if (export.ExportType.Contains("StaticMeshComponent", StringComparison.OrdinalIgnoreCase))
                {
                    if (export.TryGetValue(out FPackageIndex? meshIndex, "StaticMesh") && meshIndex != null)
                    {
                        var meshPath = meshIndex.ResolvedObject?.GetPathName() ?? "";
                        if (string.IsNullOrEmpty(meshPath) || meshPath.StartsWith("/Engine")) continue;

                        uniqueMeshPaths.Add(meshPath);
                        export.TryGetValue(out FVector compLoc, "RelativeLocation");
                        export.TryGetValue(out FRotator compRot, "RelativeRotation");
                        export.TryGetValue(out FVector compScale, "RelativeScale3D");
                        if (compScale.IsZero()) compScale = new FVector(1, 1, 1);

                        // إضافة الكائن الأساسي
                        erangelObjects.Add(new
                        {
                            Tile = file.Name,
                            Mesh = meshPath,
                            Loc = new[] { compLoc.X, compLoc.Y, compLoc.Z },
                            Rot = new[] { compRot.Pitch, compRot.Yaw, compRot.Roll },
                            Scale = new[] { compScale.X, compScale.Y, compScale.Z }
                        });
                    }
                }
            }
        }
        catch { }
    }
}

File.WriteAllText(Path.Combine(outDir, "erangel_layout.json"), JsonConvert.SerializeObject(erangelObjects));
Console.WriteLine($"Saved {erangelObjects.Count} placements. Exporting {uniqueMeshPaths.Count} unique meshes...");

var exportOptions = new ExporterOptions
{
    MeshFormat = EMeshFormat.Gltf2,
    TextureFormat = ETextureFormat.Png,
    ExportMaterials = true
};

int exportedCount = 0;
foreach (var path in uniqueMeshPaths)
{
    try
    {
        var assetPath = path.Split('.')[0].Replace("/Game/", "ShadowTrackerExtra/Content/");
        if (provider.TryLoadObject<UStaticMesh>(path, out var staticMesh))
        {
            var exporter = new MeshExporter(staticMesh, exportOptions, false);
            exporter.TryWriteToDir(new DirectoryInfo(meshesDir), out _, out _);
            exportedCount++;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Failed mesh {path}: {ex.Message}");
    }
}

Console.WriteLine($"Successfully exported {exportedCount} glTF meshes.");
