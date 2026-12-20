using System.Text.Json;
using Shturmap.Game.Screenshots;

namespace Shturmap.Cli.Ocr;

/// <summary>Developer-only raw Windows OCR. Its files stay local; no recognised words, filenames or paths on stdout.</summary>
internal static class OcrDump
{
    public static async Task RunAsync(List<string> args)
    {
        if (args.Count is not (1 or 3) || args.Count == 3 && args[1] != "--out")
        {
            Console.Error.WriteLine("Usage: shturmap-cli ocr-dump <png|folder> [--out <folder>]");
            Environment.ExitCode = 1;
            return;
        }
        var input = args[0];
        var folder = Directory.Exists(input);
        if (!folder && (!File.Exists(input) || !string.Equals(Path.GetExtension(input), ".png", StringComparison.OrdinalIgnoreCase)))
        {
            Console.Error.WriteLine("Input must be a PNG file or a folder of PNG files.");
            Environment.ExitCode = 1;
            return;
        }
        var reader = PictureOcrReader.Create();
        if (reader is null)
        {
            Console.Error.WriteLine("This Windows has no English text recognition.");
            Environment.ExitCode = 1;
            return;
        }
        var output = args.Count == 3 ? args[2] : folder ? input : Path.GetDirectoryName(Path.GetFullPath(input))!;
        try
        {
            List<string> files = folder ? Directory.EnumerateFiles(input).Where(p => string.Equals(Path.GetExtension(p), ".png", StringComparison.OrdinalIgnoreCase)).Order().ToList() : [input];
            Directory.CreateDirectory(output);
            foreach (var file in files)
            {
                using var picture = await MenuPicture.OpenAsync(file);
                if (picture is null)
                {
                    Console.Error.WriteLine("A PNG could not be opened whole. No OCR was written for it.");
                    Environment.ExitCode = 1;
                    continue;
                }
                var result = await reader.ReadAsync(picture);
                var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true });
                await File.WriteAllTextAsync(Path.Combine(output, Path.GetFileNameWithoutExtension(file) + ".json"), json);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            // Exception messages can carry the input's private path or a word from the screenshot.
            Console.Error.WriteLine("OCR dump failed while reading or writing a local file.");
            Environment.ExitCode = 1;
        }
    }
}
