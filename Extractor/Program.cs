using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Objects;
using CUE4Parse.UE4.Objects.Core.Math;
using CUE4Parse_Conversion;
using CUE4Parse_Conversion.Meshes;
using CUE4Parse_Conversion.Textures;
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

                        // التحقق من وجود نسخ متعددة (HISM / ISM) داخل نفس المكوّن
                        if (export.TryGetValue(out UScriptArray? instances, "PerInstanceSMData") && instances != null && instances.Properties.Count > 0)
                        {
                            foreach (var instTag in instances.Properties)
                            {
                                if (instTag.GenericValue is FStructFallback instStruct &&
                                    instStruct.TryGetValue(out FMatrix transform, "Transform"))
                                {
                                    var origin = transform.GetOrigin();
                                    var rot = transform.Rotator();
                                    var scale = transform.GetScaleVector();
                                    erangelObjects.Add(new
                                    {
                                        Tile = file.Name,
                                        Mesh = meshPath,
                                        Loc = new[] { compLoc.X + origin.X, compLoc.Y + origin.Y, compLoc.Z + origin.Z },
                                        Rot = new[] { rot.Pitch, rot.Yaw, rot.Roll },
                                        Scale = new[] { scale.X * compScale.X, scale.Y * compScale.Y, scale.Z * compScale.Z }
                                    });
                                }
                            }
                        }
                        else
                        {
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
        }
        catch { }
    }
}

File.WriteAllText(Path.Combine(outDir, "erangel_layout.json"), JsonConvert.SerializeObject(erangelObjects));
Console.WriteLine($"Saved {erangelObjects.Count} total placements. Exporting {uniqueMeshPaths.Count} unique meshes...");

var exportOptions = new ExporterOptions
{
    MeshFormat = EMeshFormat.ActorX,
    TextureFormat = ETextureFormat.Png,
    ExportMaterials = false
};

int exportedCount = 0;
foreach (var path in uniqueMeshPaths)
{
    try
    {
        // تحويل المسار من /Game/... إلى المسار الكامل داخل ShadowTrackerExtra
        var cleanPath = path.Split('.')[0].Replace("/Game/", "ShadowTrackerExtra/Content/");
        if (provider.TryLoadObject<UStaticMesh>(path, out var staticMesh) ||
            provider.TryLoadObject<UStaticMesh>(cleanPath, out staticMesh))
        {
            var exporter = new MeshExporter(staticMesh, exportOptions);
            exporter.TryWriteToDir(new DirectoryInfo(meshesDir), out _, out _);
            exportedCount++;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Failed mesh {path}: {ex.Message}");
    }
}

var exportedFiles = Directory.GetFiles(meshesDir, "*.*", SearchOption.AllDirectories);
Console.WriteLine($"Successfully exported {exportedCount} ActorX meshes ({exportedFiles.Length} files on disk).");
 
