using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Versions;
using CUE4Parse.UE4.Objects.UObject;
using CUE4Parse.UE4.Assets.Exports.StaticMesh;
using CUE4Parse.UE4.Assets.Exports.Component.StaticMesh;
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

                        // قراءة نسخ المباني والأشجار مباشرة من كلاس UInstancedStaticMeshComponent
                        if (export is UInstancedStaticMeshComponent ism && ism.PerInstanceSMData != null && ism.PerInstanceSMData.Length > 0)
                        {
                            foreach (var inst in ism.PerInstanceSMData)
                            {
                                var t = inst.TransformData;
                                var rot = t.Rotation.Rotator();
                                var sc = t.Scale3D;
                                if (sc.IsZero()) sc = new FVector(1, 1, 1);

                                erangelObjects.Add(new
                                {
                                    Mesh = meshPath,
                                    Loc = new[] { compLoc.X + t.Translation.X, compLoc.Y + t.Translation.Y, compLoc.Z + t.Translation.Z },
                                    Rot = new[] { rot.Pitch, rot.Yaw, rot.Roll },
                                    Scale = new[] { sc.X * compScale.X, sc.Y * compScale.Y, sc.Z * compScale.Z }
                                });
                            }
                        }
                        else
                        {
                            erangelObjects.Add(new
                            {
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
Console.WriteLine($"Saved {erangelObjects.Count} total placements! Exporting {uniqueMeshPaths.Count} unique meshes...");

var uassetLookup = provider.Files.Values
    .Where(f => f.Name.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
    .ToList();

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
        var relPath = path.Split('.')[0].Replace("/Game/", "") + ".uasset";
        var matchedFile = uassetLookup.FirstOrDefault(f => f.Path.EndsWith(relPath, StringComparison.OrdinalIgnoreCase));

        if (matchedFile != null)
        {
            var meshPkg = provider.LoadPackage(matchedFile);
            var staticMesh = meshPkg.GetExports().OfType<UStaticMesh>().FirstOrDefault();
            if (staticMesh != null)
            {
                var exporter = new MeshExporter(staticMesh, exportOptions);
                exporter.TryWriteToDir(new DirectoryInfo(meshesDir), out _, out _);
                exportedCount++;
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Failed {path}: {ex.Message}");
    }
}

var exportedFiles = Directory.GetFiles(meshesDir, "*.*", SearchOption.AllDirectories);
Console.WriteLine($"Exported {exportedCount}/{uniqueMeshPaths.Count} meshes ({exportedFiles.Length} files on disk).");
