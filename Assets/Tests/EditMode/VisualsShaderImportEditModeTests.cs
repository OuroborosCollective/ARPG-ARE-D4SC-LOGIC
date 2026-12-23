using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    public sealed class VisualsShaderImportEditModeTests
    {
        private const string ResourcesVisualsRoot = "Assets/Resources/ARE/Visuals";
        private const string DuskbaneCastleRoot = "Assets/PrivateArt/DuskbaneCastle";
        private const string InternalErrorShaderName = "Hidden/InternalErrorShader";
        private static readonly string[] ShaderExtensions = { ".shader", ".shadergraph", ".shadersubgraph" };

        internal static bool IsBrokenShader(Shader shader)
        {
            if (shader == null)
                return true;
            if (string.Equals(shader.name, InternalErrorShaderName, StringComparison.Ordinal))
                return true;
            if (!shader.isSupported)
                return true;
            if (ShaderUtil.ShaderHasError(shader))
                return true;
            var messages = ShaderUtil.GetShaderMessages(shader);
            return messages != null && messages.Any(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error);
        }

        internal static List<string> FindShaderAssetFailures(string rootAssetFolder)
        {
            var failures = new List<string>();
            if (!Directory.Exists(rootAssetFolder))
                return failures;

            var files = Directory.EnumerateFiles(rootAssetFolder, "*.*", SearchOption.AllDirectories)
                .Where(path => ShaderExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.Ordinal);

            foreach (var file in files)
            {
                var assetPath = file.Replace('\\', '/');
                var ext = Path.GetExtension(assetPath);
                if (string.Equals(ext, ".shadersubgraph", StringComparison.OrdinalIgnoreCase))
                {
                    var mainAsset = AssetDatabase.LoadMainAssetAtPath(assetPath);
                    if (mainAsset == null || mainAsset is DefaultAsset)
                        failures.Add($"{assetPath}: failed to import subgraph (mainAsset={(mainAsset == null ? "null" : mainAsset.GetType().Name)})");
                    continue;
                }

                var shader = AssetDatabase.LoadAssetAtPath<Shader>(assetPath);
                if (shader == null)
                {
                    var mainAsset = AssetDatabase.LoadMainAssetAtPath(assetPath);
                    failures.Add($"{assetPath}: failed to import as Shader (mainAsset={(mainAsset == null ? "null" : mainAsset.GetType().Name)})");
                    continue;
                }

                if (string.Equals(shader.name, InternalErrorShaderName, StringComparison.Ordinal))
                {
                    failures.Add($"{assetPath}: resolved to {InternalErrorShaderName}");
                    continue;
                }

                if (!shader.isSupported)
                    failures.Add($"{assetPath}: shader '{shader.name}' is not supported on active graphics API");

                if (ShaderUtil.ShaderHasError(shader))
                {
                    var errors = ShaderUtil.GetShaderMessages(shader)
                        .Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        .Select(m => $"L{m.line}: {m.message}");
                    failures.Add($"{assetPath}: shader '{shader.name}' has compile errors ({string.Join("; ", errors)})");
                }
            }

            return failures;
        }

        internal static List<string> FindBrokenMaterialShaders(string rootAssetFolder)
        {
            var failures = new List<string>();
            if (!Directory.Exists(rootAssetFolder))
                return failures;

            var matFiles = Directory.EnumerateFiles(rootAssetFolder, "*.mat", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal);

            foreach (var file in matFiles)
            {
                var assetPath = file.Replace('\\', '/');
                var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (mat == null)
                {
                    failures.Add($"{assetPath}: failed to load Material");
                    continue;
                }

                if (IsBrokenShader(mat.shader))
                {
                    var shaderName = mat.shader != null ? mat.shader.name : "null";
                    failures.Add($"{assetPath}: material references broken/unsupported shader '{shaderName}'");
                }
            }

            return failures;
        }

        [Test]
        public void AllShadersUnderResourcesVisualsImportWithoutErrors()
        {
            var failures = FindShaderAssetFailures(ResourcesVisualsRoot);
            Assert.IsEmpty(failures, "Broken shaders under Resources/ARE/Visuals:\n" + string.Join("\n", failures));
        }

        [Test]
        public void AllDuskbaneCastleShadersAndMaterialsImportWithoutErrorsWhenPresent()
        {
            if (!Directory.Exists(DuskbaneCastleRoot))
                return;

            var shaderFailures = FindShaderAssetFailures(DuskbaneCastleRoot);
            var materialFailures = FindBrokenMaterialShaders(DuskbaneCastleRoot);
            var allFailures = shaderFailures.Concat(materialFailures).ToList();
            Assert.IsEmpty(allFailures, "Broken shaders/materials under DuskbaneCastle:\n" + string.Join("\n", allFailures));
        }

        [Test]
        public void ShaderImportGuardFlagsNullAndInternalErrorShader()
        {
            Assert.IsTrue(IsBrokenShader(null), "Null shader must be flagged as broken");
            var errorShader = Shader.Find(InternalErrorShaderName);
            if (errorShader != null)
                Assert.IsTrue(IsBrokenShader(errorShader), "Hidden/InternalErrorShader must be flagged as broken");

            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Assert.IsNotNull(urpLit, "Universal Render Pipeline/Lit must exist in the URP project");
            Assert.IsFalse(IsBrokenShader(urpLit), "Universal Render Pipeline/Lit must import without errors");
        }
    }
}
