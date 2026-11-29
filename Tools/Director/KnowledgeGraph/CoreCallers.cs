using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

/// <summary>Inspect the source revision named on the command line, even with a dirty working tree.</summary>
internal static class CoreCallers
{
    private static readonly string[] Roots = {
        "Assets/Scripts/Core", "Assets/AshenCrypt/MemoryForge/Core", "Assets/AshenCrypt/WorldForge/Core"
    };

    private sealed record Reference(string Caller, string Callee, string Path, int Line, int Column);

    public static object Find(string revision, string name)
    {
        if (revision.Length != 40 || revision.Any(c => !char.IsAsciiHexDigitLower(c)))
            throw new ArgumentException("Expected a lowercase Git commit SHA.");
        var trees = TreesAtCommit(revision);
        var platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
        var references = platformAssemblies.Split(Path.PathSeparator)
            .Where(file => Path.GetDirectoryName(file) == Path.GetDirectoryName(typeof(object).Assembly.Location))
            .Select(file => MetadataReference.CreateFromFile(file));
        var compilation = CSharpCompilation.Create("AshenCoreIndex", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var declarations = new HashSet<string>(StringComparer.Ordinal);
        var calls = new List<Reference>();
        string simpleName = name.Split('.').Last();
        foreach (var tree in trees)
        {
            var root = tree.GetRoot();
            var model = compilation.GetSemanticModel(tree);
            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>()
                .Where(m => m.Identifier.ValueText == simpleName))
            {
                var symbol = model.GetDeclaredSymbol(method);
                if (symbol != null && QualifiedName(symbol) == name)
                    declarations.Add(symbol.GetDocumentationCommentId());
            }
            foreach (var site in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                SimpleNameSyntax targetName = site.Expression switch {
                    MemberAccessExpressionSyntax access => access.Name,
                    MemberBindingExpressionSyntax binding => binding.Name,
                    SimpleNameSyntax identifier => identifier,
                    _ => null
                };
                if (targetName?.Identifier.ValueText != simpleName) continue;
                if (model.GetSymbolInfo(site).Symbol is not IMethodSymbol resolved) continue;
                var target = (resolved.ReducedFrom ?? resolved).OriginalDefinition;
                if (QualifiedName(target) != name || target.DeclaringSyntaxReferences.Length == 0) continue;
                // Local functions and lambdas are attributed to their lexically enclosing named method.
                var caller = site.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault();
                if (caller == null) continue;
                string callerId = model.GetDeclaredSymbol(caller)?.GetDocumentationCommentId();
                if (callerId == null) continue;
                var at = site.GetLocation().GetLineSpan().StartLinePosition;
                calls.Add(new Reference(callerId, target.GetDocumentationCommentId(), tree.FilePath,
                                        at.Line + 1, at.Character + 1));
            }
        }
        if (declarations.Count == 0) throw new ArgumentException("Unknown Core method: " + name);
        return new {
            Contract = "ashen.core-callers.v1", SourceRevision = revision, Proof = "STATIC",
            Definitions = declarations.OrderBy(id => id, StringComparer.Ordinal),
            CallSites = calls.OrderBy(r => r.Path, StringComparer.Ordinal).ThenBy(r => r.Line).ThenBy(r => r.Column)
        };
    }

    private static string QualifiedName(IMethodSymbol symbol) =>
        symbol.ContainingType.ToDisplayString() + "." + symbol.Name;

    private static List<SyntaxTree> TreesAtCommit(string revision)
    {
        var options = new ProcessStartInfo("git") {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false
        };
        foreach (string arg in new[] { "archive", "--format=tar", revision, "--" }.Concat(Roots))
            options.ArgumentList.Add(arg);
        using var git = Process.Start(options);
        var errors = git.StandardError.ReadToEndAsync();
        using var tar = new TarReader(git.StandardOutput.BaseStream);
        var trees = new List<SyntaxTree>();
        long bytes = 0;
        try
        {
            for (TarEntry entry; (entry = tar.GetNextEntry()) != null;)
            {
                if (!entry.Name.EndsWith(".cs", StringComparison.Ordinal) ||
                    entry.EntryType != TarEntryType.RegularFile) continue;
                bytes += entry.Length;
                if (trees.Count >= 1024 || bytes > 32L * 1024 * 1024)
                    throw new InvalidDataException("Core index exceeds its inspection quota.");
                var source = SourceText.From(entry.DataStream);
                trees.Add(CSharpSyntaxTree.ParseText(source, path: entry.Name));
            }
            // git archive may append zero-filled tar padding after the reader's end marker.
            git.StandardOutput.BaseStream.CopyTo(Stream.Null);
            git.WaitForExit();
            if (git.ExitCode != 0) throw new InvalidDataException(errors.GetAwaiter().GetResult().Trim());
        }
        finally
        {
            if (!git.HasExited) git.Kill();
        }
        return trees;
    }
}
