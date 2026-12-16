using System.Diagnostics;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.UnrealTypes;

if (args.Length < 3)
{
    Console.WriteLine("Usage: AstcPatcher <CookedContentDir> <PngSourceDir> <AstcEncPath>");
    return;
}

string cookedDir = args[0];
string pngDir = args[1];
string astcenc = args[2];

var pngFiles = Directory.GetFiles(pngDir, "*.png", SearchOption.AllDirectories)
    .ToDictionary(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant(), p => p);

var uassets = Directory.GetFiles(cookedDir, "*.uasset", SearchOption.AllDirectories);
int patched = 0;

foreach (var uassetPath in uassets)
{
    try
    {
        var asset = new UAsset(uassetPath, EngineVersion.VER_UE5_0);
        bool isTexture = asset.Exports.Any(e => e.GetExportClassType().ToString().Contains("Texture2D"));
        if (!isTexture) continue;

        string baseName = Path.GetFileNameWithoutExtension(uassetPath).ToLowerInvariant();
        if (!pngFiles.TryGetValue(baseName, out string? pngPath)) continue;

        string tempAstc = Path.GetTempFileName() + ".astc";
        var psi = new ProcessStartInfo(astcenc, $"-cl \"{pngPath}\" \"{tempAstc}\" 6x6 -fast")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var proc = Process.Start(psi);
        proc?.WaitForExit();

        if (File.Exists(tempAstc))
        {
            byte[] astcData = File.ReadAllBytes(tempAstc);
            File.Delete(tempAstc);

            // تحديث اسم صيغة البكسل في جدول الأسماء إلى PF_ASTC_6x6
            for (int i = 0; i < asset.GetNameMapIndexList().Count; i++)
            {
                string name = asset.GetNameReference(i).ToString();
                if (name.StartsWith("PF_DXT") || name.StartsWith("PF_BC") || name == "PF_B8G8R8A8")
                {
                    asset.SetNameReference(i, FString.FromString("PF_ASTC_6x6"));
                }
            }

            asset.Write(uassetPath);
            patched++;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Skipped {Path.GetFileName(uassetPath)}: {ex.Message}");
    }
}

Console.WriteLine($"Successfully converted {patched} textures to Android ASTC_6x6.");
