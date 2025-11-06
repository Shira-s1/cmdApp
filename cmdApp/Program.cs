using System;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        var root = new RootCommand("CLI tool for bundling code files into a single file");

        // ================== bundle command ==================
        var bundle = new Command("bundle", "Bundles code files from a directory into a single file.");

        var languagesOpt = new Option<string[]>(new[] { "--language", "-l" }, "Languages or 'all'") { IsRequired = true };
        var outputOpt = new Option<string>(new[] { "--output", "-o" }, () => "bundle.txt", "Output file");
        var noteOpt = new Option<bool>(new[] { "--note", "-n" }, "Add comment with source path");
        var sortOpt = new Option<string>(new[] { "--sort", "-s" }, () => "name", "Sort order: 'name' or 'type'");
        var removeEmptyOpt = new Option<bool>(new[] { "--remove-empty-lines", "-r" }, "Remove empty lines");
        var authorOpt = new Option<string>(new[] { "--author", "-a" }, "Bundle author");

        bundle.AddOption(languagesOpt);
        bundle.AddOption(outputOpt);
        bundle.AddOption(noteOpt);
        bundle.AddOption(sortOpt);
        bundle.AddOption(removeEmptyOpt);
        bundle.AddOption(authorOpt);

        bundle.SetHandler(async (languages, output, note, sort, remove, author) =>
        {
            var langMap = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                {"csharp", new[] {"cs", "cshtml"}},
                {"python", new[] {"py"}},
                {"c", new[] {"c", "h"}},
                {"java", new[] {"java"}},
                {"javascript", new[] {"js"}},
                {"html", new[] {"html", "htm"}},
                {"css", new[] {"css"}},
                {"text", new[] {"txt"}}
            };

            // ---- ולידציה ל-sort ----
            if (sort != "name" && sort != "type")
            {
                Console.WriteLine("❌ Error: Sort option must be either 'name' or 'type'.");
                return;
            }

            string currentDir = Directory.GetCurrentDirectory();
            List<string> extensions = new();

            // ---- קביעת אילו סוגי קבצים לכלול ----
            if (languages.Length == 1 && languages[0].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                extensions = Directory.GetFiles(currentDir, "*.*", SearchOption.AllDirectories)
                    .Select(f => Path.GetExtension(f).TrimStart('.').ToLowerInvariant())
                    .Distinct()
                    .ToList();
            }
            else
            {
                foreach (var lang in languages)
                {
                    if (langMap.TryGetValue(lang, out var exts))
                        extensions.AddRange(exts);
                    else
                        extensions.Add(lang.ToLowerInvariant());
                }
            }

            // ---- פונקציה לסריקת קבצים עם טיפול בשגיאות ----
            List<string> GetFilesSafe(string dir)
            {
                var list = new List<string>();
                try
                {
                    foreach (var file in Directory.GetFiles(dir))
                    {
                        var ext = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
                        if (extensions.Contains(ext))
                            list.Add(file);
                    }

                    foreach (var subDir in Directory.GetDirectories(dir))
                    {
                        // דילוג על תיקיות לא רצויות
                        if (subDir.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                            subDir.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") ||
                            subDir.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}") ||
                            subDir.Contains($"{Path.DirectorySeparatorChar}debug{Path.DirectorySeparatorChar}"))
                            continue;

                        list.AddRange(GetFilesSafe(subDir));
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    // דילוג שקט על תיקיות חסומות
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ Warning: {ex.Message}");
                }
                return list;
            }

            var files = GetFilesSafe(currentDir);

            if (!files.Any())
            {
                Console.WriteLine("No matching files found.");
                return;
            }

            // ---- מיון לפי שם או סוג ----
            files = sort == "type"
                ? files.OrderBy(f => Path.GetExtension(f)).ToList()
                : files.OrderBy(f => Path.GetFileName(f)).ToList();

            // ---- כתיבה לקובץ עם טיפול בשגיאות ----
            try
            {
                using var writer = new StreamWriter(output);
                if (!string.IsNullOrWhiteSpace(author))
                    await writer.WriteLineAsync($"// Author: {author}");

                foreach (var file in files)
                {
                    if (note)
                    {
                        var rel = Path.GetRelativePath(currentDir, file);
                        await writer.WriteLineAsync($"// Source: {rel}");
                    }

                    var lines = File.ReadAllLines(file);
                    if (remove)
                        lines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();

                    foreach (var line in lines)
                        await writer.WriteLineAsync(line);

                    await writer.WriteLineAsync();
                }

                Console.WriteLine($"✅ Bundle created successfully: {output}");
            }
            catch (UnauthorizedAccessException)
            {
                Console.WriteLine("❌ Access denied. Please choose a folder where you have write permissions.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error: {ex.Message}");
            }

        }, languagesOpt, outputOpt, noteOpt, sortOpt, removeEmptyOpt, authorOpt);

        root.AddCommand(bundle);

        // ================== create-rsp command ==================
        var rsp = new Command("create-rsp", "Create a Response File (.rsp) for the 'bundle' command.");
        rsp.SetHandler(() =>
        {
            try
            {
                Console.Write("Enter languages (comma separated or 'all'): ");
                var langs = Console.ReadLine() ?? "all";

                Console.Write("Enter output file name or full path: ");
                var output = Console.ReadLine() ?? "bundle.txt";

                Console.Write("Add notes? (y/n): ");
                bool note = (Console.ReadLine()?.Trim().ToLower() == "y");

                Console.Write("Sort order ('name'/'type'): ");
                var sort = Console.ReadLine()?.Trim().ToLower() ?? "name";
                if (sort != "name" && sort != "type")
                {
                    Console.WriteLine("❌ Invalid sort, using default 'name'.");
                    sort = "name";
                }

                Console.Write("Remove empty lines? (y/n): ");
                bool remove = (Console.ReadLine()?.Trim().ToLower() == "y");

                Console.Write("Author name: ");
                var author = Console.ReadLine() ?? "";

                Console.Write("Enter .rsp file name: ");
                var rspFile = Console.ReadLine() ?? "bundle.rsp";

                var cmd = $"bundle -l {langs.Replace(",", " ")} -o \"{output}\"";
                if (note) cmd += " -n";
                if (!string.IsNullOrEmpty(sort)) cmd += $" -s {sort}";
                if (remove) cmd += " -r";
                if (!string.IsNullOrEmpty(author)) cmd += $" -a \"{author}\"";

                File.WriteAllText(rspFile, cmd);
                Console.WriteLine($"\n✅ Response file created: {rspFile}");
                Console.WriteLine($"To run it: dotnet run -- @{rspFile}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Failed to create .rsp file: {ex.Message}");
            }
        });

        root.AddCommand(rsp);

        return await root.InvokeAsync(args);
    }
}
