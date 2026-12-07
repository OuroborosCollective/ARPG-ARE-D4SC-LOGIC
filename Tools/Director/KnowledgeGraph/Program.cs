using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using AreArpg.Core;
using AshenCrypt.WorldForge.Core;
using AshenCrypt.MemoryForge;

internal static class Program
{
    private const string Usage =
        "Usage: KnowledgeGraph <full-source-SHA> <save-file> <export|unverified|dependents NODE|why FROM TO> [--map FILE ...]\n" +
        "       KnowledgeGraph <full-source-SHA> callers QUALIFIED_METHOD | observe-camp | verify-camp RECEIPT SHA256\n" +
        "       KnowledgeGraph <full-source-SHA> <observe-learning|measure-learning> SCENARIO SEED | verify-learning RECEIPT SHA256\n" +
        "       KnowledgeGraph <full-source-SHA> train-controller | measure-controller | verify-controller RECEIPT SHA256\n" +
        "       KnowledgeGraph <full-source-SHA> inspect-camp RECEIPT SHA256 <export|unverified|dependents NODE|why FROM TO>";

    private static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        try
        {
            string version = typeof(Program).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (version == null || !version.EndsWith("+" + args[0], StringComparison.Ordinal))
                throw new InvalidDataException("Requested revision differs from the CLI build revision.");

            if (args[1] == "train-controller" && args.Length == 2)
            {
                Console.OpenStandardOutput().Write(OfflineNeuralTrainer.Train(args[0]));
                return 0;
            }
            if (args[1] == "measure-controller" && args.Length == 2)
            {
                Console.WriteLine(JsonSerializer.Serialize(OfflineNeuralTrainer.Measure(args[0])));
                return 0;
            }
            if (args[1] == "verify-controller" && args.Length == 4)
            {
                Console.WriteLine(JsonSerializer.Serialize(OfflineNeuralTrainer.Verify(args[0], args[2], args[3])));
                return 0;
            }
            if (args[1] == "observe-camp" && args.Length == 2)
            {
                Console.OpenStandardOutput().Write(CampReplay.Observe(args[0]));
                return 0;
            }
            if (args[1] == "verify-camp" && args.Length == 4)
            {
                Console.WriteLine(JsonSerializer.Serialize(CampReplay.Verify(args[0], args[2], args[3])));
                return 0;
            }
            if ((args[1] == "observe-learning" || args[1] == "measure-learning") && args.Length == 4)
            {
                if (!ulong.TryParse(args[3], System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out ulong seed) ||
                    seed.ToString(System.Globalization.CultureInfo.InvariantCulture) != args[3])
                    throw new ArgumentException("Learning replay requires a canonical unsigned seed.");
                Console.OpenStandardOutput().Write(args[1] == "observe-learning"
                    ? LearningReplay.Observe(args[0], args[2], seed) : LearningReplay.Measure(args[0], args[2], seed));
                return 0;
            }
            if (args[1] == "verify-learning" && args.Length == 4)
            {
                Console.WriteLine(JsonSerializer.Serialize(LearningReplay.Verify(args[0], args[2], args[3])));
                return 0;
            }
            if (args[1] == "inspect-camp")
            {
                if (args.Length < 5) throw new ArgumentException(Usage);
                Console.WriteLine(JsonSerializer.Serialize(ObservedCampGraph.Query(args[0], args[2], args[3], args[4..])));
                return 0;
            }
            if (args.Length < 3) throw new ArgumentException(Usage);
            if (args[1] == "callers" && args.Length == 3)
            {
                Console.WriteLine(JsonSerializer.Serialize(CoreCallers.Find(args[0], args[2])));
                return 0;
            }

            using var input = File.OpenRead(args[1]);
            if (input.Length > 32 * 1024 * 1024)
                throw new InvalidDataException("Save exceeds the 32 MiB inspection limit.");
            using var reader = new StreamReader(input, new UTF8Encoding(false, true), false);
            string token = reader.ReadToEnd().TrimEnd('\r', '\n');
            int mapIndex = Array.IndexOf(args, "--map", 3);
            var maps = mapIndex >= 0 ? ReadMaps(args, mapIndex) : null;
            int argumentCount = mapIndex >= 0 ? mapIndex : args.Length;
            if (!CharacterProgression.TryLoad(token, maps, out var progression))
                throw new InvalidDataException("Save failed Core validation. Journey and regional checkpoints require their original --map inputs.");
            if (progression.Social.Forge == null)
                throw new InvalidDataException("This save has no canonical Forge archive.");

            var graph = CausalKnowledgeGraph.Build(progression.Social.Forge.Archive, args[0]);
            object result = (args[2], argumentCount) switch
            {
                ("export", 3) => new { graph.Nodes, graph.Edges },
                ("unverified", 3) => graph.Edges.Where(edge => edge.ValidationStatus == "SOURCE_ONLY"),
                ("dependents", 4) => graph.Dependents(args[3]),
                ("why", 5) => graph.Why(args[3], args[4]),
                _ => throw new ArgumentException(Usage)
            };
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                graph.Contract, graph.SourceRevision, graph.Digest,
                Proof = "SOURCE_ONLY", Query = args[2], Result = result
            }));
            return 0;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is ArgumentException || error is InvalidOperationException ||
                                      error is InvalidDataException || error is FormatException)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    private static JourneyMapCatalog ReadMaps(string[] args, int start)
    {
        int count = args.Length - start - 1;
        if (count < 1 || count > 16)
            throw new ArgumentException("Supply between one and sixteen baked map files after --map.");
        var maps = new ForgedWorldMap[count];
        for (int i = 0; i < count; i++)
        {
            string path = args[start + 1 + i];
            if (new FileInfo(path).Length > 4 * 1024 * 1024)
                throw new InvalidDataException("Map exceeds the 4 MiB inspection limit.");
            maps[i] = ForgedWorldMap.FromBytes(File.ReadAllBytes(path));
        }
        var regional = maps.Where(map => BorderlandMaps.IsRegional(map.ContentHash)).ToArray();
        BorderlandMaps borderland = null;
        if (regional.Length != 0)
        {
            var road = regional.SingleOrDefault(map => map.ContentHash == BorderlandMaps.RoadHash);
            var mill = regional.SingleOrDefault(map => map.ContentHash == BorderlandMaps.MillHash);
            borderland = new BorderlandMaps(road, mill, maps.SingleOrDefault(map => BorderlandMaps.IsFjord(map.ContentHash)));
        }
        return new JourneyMapCatalog(borderland, maps.Where(map => !BorderlandMaps.IsRegional(map.ContentHash) &&
            !BorderlandMaps.IsFjord(map.ContentHash)).ToArray());
    }
}
