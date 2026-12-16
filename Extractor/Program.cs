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
var exportTypesSummary = new Dictionary<string, int>();
var sampleProperties = new List<string>();

foreach (var file in provider.Files.Values)
{
    if (file.Path.Contains("Shooting_Range", StringComparison.OrdinalIgnoreCase) &&
        file.Name.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
    {
        var pkg = provider.LoadPackage(file);
        foreach (var export in pkg.GetExports())
        {
            exportTypesSummary[export.ExportType] = exportTypesSummary.GetValueOrDefault(export.ExportType, 0) + 1;

            if (sampleProperties.Count < 40 && export.Properties.Count > 0)
            {
                var propNames = string.Join(", ", export.Properties.Select(p => $"{p.Name.Text} ({p.Tag?.GetType().Name})"));
                sampleProperties.Add($"[{file.Name}] {export.ExportType} '{export.Name}': {propNames}");
            }

            // التقاط أي كائن يحتوي على StaticMesh بغض النظر عن اسم الكلاس
            var meshProp = export.Properties.FirstOrDefault(p => p.Name.Text.Contains("StaticMesh", StringComparison.OrdinalIgnoreCase));
            if (meshProp != null)
            {
                export.TryGetValue(out object? loc, "RelativeLocation");
                export.TryGetValue(out object? rot, "RelativeRotation");
                export.TryGetValue(out object? scale, "RelativeScale3D");

                mapObjects.Add(new
                {
                    Map = file.Name,
                    Type = export.ExportType,
                    Component = export.Name,
                    Mesh = meshProp.Tag?.GenericValue?.ToString() ?? "Found",
                    Location = loc,
                    Rotation = rot,
                    Scale = scale
                });
            }
        }
    }
}

File.WriteAllText(Path.Combine(outDir, "types_and_props.txt"),
    "=== EXPORT TYPES ===\n" +
    string.Join("\n", exportTypesSummary.OrderByDescending(x => x.Value).Select(x => $"{x.Key}: {x.Value}")) +
    "\n\n=== SAMPLE PROPERTIES ===\n" +
    string.Join("\n", sampleProperties));

File.WriteAllText(Path.Combine(outDir, "shooting_range_layout.json"), JsonConvert.SerializeObject(mapObjects, Formatting.Indented));
Console.WriteLine($"Extracted {mapObjects.Count} items.");
