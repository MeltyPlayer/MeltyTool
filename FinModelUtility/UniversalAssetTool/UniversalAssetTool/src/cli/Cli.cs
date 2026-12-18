using System.Reflection;
using System.Reflection.Emit;

using CommandLine;

using fin.io;
using fin.io.bundles;
using fin.model.io;
using fin.model.io.exporters;
using fin.model.io.exporters.assimp.indirect;
using fin.model.processing;
using fin.util.asserts;
using fin.util.types;

using uni.games;

namespace uni.cli;

public interface IMassExporterOptions {
  void ExportAll();
}

public class MassExporterOptions<TGatherer> : IMassExporterOptions
    where TGatherer : INamedFileBundleGatherer, new() {
  public void ExportAll() => ExporterUtil.ExportAllForCli(new TGatherer());
}

public static class Cli {
  public static void Run(string[] args,
                         Action launchUi,
                         Action? runDebug = null) {
    if (args is [] or ["ui"]) {
      ConsoleUtil.ShowConsole();
      launchUi();
      return;
    }

    IEnumerable<Error>? errors = null;

    if (args is [] or ["ui"]) {
      ConsoleUtil.ShowConsole();
      launchUi();
      return;
    }

    var massExporterOptionsModule
        = AssemblyBuilder
          .DefineDynamicAssembly(
              new AssemblyName("MassExporterOptionsAssembly"),
              AssemblyBuilderAccess.Run)
          .DefineDynamicModule("MassExporterOptionsModule");

    var massExporterOptions
        = TypesUtil.GetAllImplementationTypes<INamedFileBundleGatherer>()
                   .Select(fbgType => fbgType.GetConstructor([])
                                             .AssertNonnull()
                                             .Invoke(null)
                                             .AssertAsA<
                                                 INamedFileBundleGatherer>())
                   .Where(fbg => fbg.IsListed)
                   .Select(fbg => {
                     var name = fbg.Name;
                     var title = fbg.Title;
                     
                     var typeBuilder = massExporterOptionsModule.DefineType(
                         $"MassExporterOptions_{name}",
                         TypeAttributes.Public | TypeAttributes.Class,
                         typeof(MassExporterOptions<>).MakeGenericType(
                             fbg.GetType()));

                     var verbAttributeType = typeof(VerbAttribute);
                     typeBuilder.SetCustomAttribute(
                         new CustomAttributeBuilder(
                             verbAttributeType.GetConstructor([typeof(string), typeof(bool), typeof(string[])]).AssertNonnull(),
                             [name, false, null],
                             [verbAttributeType.GetProperty("HelpText").AssertNonnull()],
                             [$"Export models en-masse from {title}{(title.EndsWith('.') || title.EndsWith('!') ? "" : ".")}"]));

                     var type = typeBuilder.CreateType();

                     return type;
                   });
    var verbTypes = massExporterOptions
                    .Concat([
                        typeof(UiOptions),
                        typeof(ListPluginOptions),
                        typeof(ConvertOptions),
                        typeof(DebugOptions),
                    ])
                    .ToArray();

    var plugins = PluginUtil.Plugins;
    Parser.Default
          .ParseArguments(args, verbTypes)
          .WithParsed((IMassExporterOptions extractorOptions)
                          => extractorOptions.ExportAll())
          .WithParsed((UiOptions _) => {
            ConsoleUtil.ShowConsole();
            launchUi();
          })
          .WithParsed((ListPluginOptions _) => {
            foreach (var plugin in plugins) {
              PrintPluginInfo_(plugin);
            }
          })
          .WithParsed((ConvertOptions convertOptions) => {
            var inputFiles =
                convertOptions.Inputs
                              .Select(input
                                          => (
                                              IReadOnlySystemFile)
                                          new FinFile(input))
                              .ToArray();
            var outputFile =
                new FinFile(convertOptions.Output);
            var frameRate = convertOptions.FrameRate;

            var issues = new List<string>();

            var nonexistentInputFiles =
                inputFiles.Where(file => !file.Exists).ToArray();
            if (nonexistentInputFiles.Length > 0) {
              foreach (var file in nonexistentInputFiles) {
                issues.Add(
                    $"Input file '{file.FullPath}' does not exist.");
              }
            }

            var supportedOutputFileTypes = new[] { ".gltf", ".glb", ".fbx" };
            if (!supportedOutputFileTypes.Contains(outputFile.FileType)) {
              issues.Add(
                  $"The output file type must one of the following: {string.Join(", ", supportedOutputFileTypes)}");
            }

            if (frameRate < 0) {
              issues.Add("Frame rate cannot be negative.");
            }

            // TODO: Verify input files
            // TODO: Verify output file
            // TODO: Warn the user if the output file already exists

            bool needsHelpGettingBestMatch = false;
            IModelImporterPlugin? bestMatch = null;
            if (issues.Count == 0) {
              bestMatch =
                  plugins.FirstOrDefault(plugin => plugin.SupportsFiles(
                                             inputFiles));

              if (bestMatch == null) {
                needsHelpGettingBestMatch = true;
                issues.Add(
                    "None of the plugins supports the full set of input files.");
              }
            }

            if (issues.Count > 0) {
              Console.WriteLine(
                  "Ran into issue(s) while trying to convert the input files:");
              foreach (var issue in issues) {
                Console.WriteLine($" - {issue}");
              }

              if (needsHelpGettingBestMatch) {
                Console.WriteLine();

                Console.WriteLine(
                    "Make sure that all of the input files satisfy at least one of the following plugins:");
                Console.WriteLine();
                foreach (var plugin in plugins) {
                  PrintPluginInfo_(plugin);
                }
              }

              return;
            }

            Console.WriteLine(
                "Importing the model with the following plugin: ");
            PrintPluginInfo_(bestMatch!);
            var model = bestMatch!.ImportAndProcess(
                inputFiles,
                frameRate);

            Console.WriteLine("Writing the output file...");
            var exporter =
                new AssimpIndirectModelExporter();
            exporter.ExportModel(new ModelExporterParams {
                Model = model, OutputFile = outputFile,
            });
          })
          .WithParsed((DebugOptions _) => runDebug?.Invoke());
  }

  private static void PrintPluginInfo_(IModelImporterPlugin plugin) {
    var width = 80;

    {
      var offset = 0;
      for (var i = 0; i < 3; ++i) {
        Console.Write('=');
        ++offset;
      }

      Console.Write(' ');
      ++offset;

      Console.Write(plugin.DisplayName);
      offset += plugin.DisplayName.Length;

      Console.Write(' ');
      ++offset;

      for (var i = offset; i < width; ++i) {
        Console.Write('=');
      }

      Console.WriteLine();
    }

    var indent = "  ";

    Console.WriteLine(
        $"{indent}{plugin.Description}");
    Console.WriteLine();

    Console.WriteLine(
        $"{indent}Known platforms:");
    foreach (var knownPlatform in plugin
                 .KnownPlatforms) {
      Console.WriteLine(
          $"{indent} - {knownPlatform}");
    }

    Console.WriteLine();

    Console.WriteLine($"{indent}Known games:");
    foreach (var knownGame in
             plugin.KnownGames) {
      Console.WriteLine(
          $"{indent} - {knownGame}");
    }

    Console.WriteLine();

    Console.WriteLine(
        $"{indent}Required extension (exactly 1 matching file must be included):");
    foreach (var mainFileExtension in
             plugin.MainFileExtensions) {
      Console.WriteLine(
          $"{indent} - {mainFileExtension}");
    }

    Console.WriteLine();


    Console.WriteLine(
        $"{indent}Supported extensions:");
    foreach (var fileExtension in plugin
                 .FileExtensions) {
      Console.WriteLine(
          $"{indent} - {fileExtension}");
    }

    Console.WriteLine();
  }
}