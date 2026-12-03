using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Explicit filesystem/Git fixtures outside the active Unity project. Real hashes and guard calls,
    /// never a Unity player build, Windows runtime, private asset provenance or Steam delivery claim.
    /// </summary>
    public sealed class WindowsBuildInputsTests
    {
        private const string Canonical = "%YAML 1.1\nPlayerSettings:\n  productName: FixtureOnly\n  ps4NPTitleSecret:\n  ps4Passcode:\n  metroCertificatePassword:\n";
        private const string PrivatePath = "Assets/PrivateFixture/input.asset";
        private const string Declaration = PrivatePath + "\0" + PrivatePath + ".meta\0";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private string temporary, project, list, revision;

        private static Type Helper
        {
            get
            {
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type = assembly.GetType("AreArpg.EditorTools.WindowsBuildInputs");
                    if (type != null) return type;
                }
                Assert.Fail("Windows input guard must be compiled into the editor.");
                return null;
            }
        }
        private static object Unwrap(Func<object> call)
        {
            try { return call(); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        }
        private static object Call(string method, params object[] args)
            => Unwrap(() => Helper.GetMethod(method, BindingFlags.Public | BindingFlags.Static).Invoke(null, args));
        private static object Invoke(object scope, string method)
            => Unwrap(() => scope.GetType().GetMethod(method).Invoke(scope, null));
        private static string Property(object scope, string name)
            => (string)Unwrap(() => scope.GetType().GetProperty(name).GetValue(scope));
        private object Begin() => Call("Begin", project, revision, list);
        private string SettingsPath => Path.Combine(project, "ProjectSettings/ProjectSettings.asset");
        private static string Projected() => Canonical.Replace("ps4NPTitleSecret:\n", "ps4NPTitleSecret: \n")
            .Replace("ps4Passcode:\n", "ps4Passcode: 0123456789ABCDEF0123456789ABCDEF\n")
            .Replace("metroCertificatePassword:\n", "metroCertificatePassword: \n");

        [SetUp]
        public void CreateIndependentGitFixture()
        {
            temporary = Path.Combine(Path.GetTempPath(), "ashen-input-fixture-" + Guid.NewGuid().ToString("N"));
            project = Path.Combine(temporary, "project");
            list = Path.Combine(temporary, "declared-private-inputs.zlist");
            Directory.CreateDirectory(project);
            Write(".gitignore", "Library/\nAssets/PrivateFixture/\n");
            Write("Assets/TrackedFixture.txt", "Tracked test fixture; not a game asset.\n");
            Write("Packages/packages-lock.json", "{\"fixtureOnly\":true}\n");
            Write("ProjectSettings/ProjectSettings.asset", Canonical);
            Git("init -q");
            Git("add .gitignore Assets/TrackedFixture.txt Packages/packages-lock.json ProjectSettings/ProjectSettings.asset");
            Git("-c user.name=WindowsInputFixture -c user.email=fixture@example.invalid -c commit.gpgsign=false commit -q -m fixture");
            revision = Git("rev-parse HEAD").Trim();
            Write(PrivatePath, "Explicit private-input fixture bytes, not licensed content.\n");
            Write(PrivatePath + ".meta", "Explicit metadata fixture bytes.\n");
            File.WriteAllText(list, Declaration, Utf8);
        }

        [TearDown]
        public void RemoveOwnedFixture()
        {
            if (temporary != null && Directory.Exists(temporary)) Directory.Delete(temporary, true);
        }

        [Test]
        public void OnlyTheObservedLiteralSerializationDeltaNormalizes()
        {
            var canonical = Utf8.GetBytes(Canonical);
            CollectionAssert.AreEqual(canonical, (byte[])Call("ValidateSettingsProjection", canonical, Utf8.GetBytes(Projected())));
            CollectionAssert.AreEqual(canonical, (byte[])Call("ValidateSettingsProjection", canonical, canonical));
        }

        [TestCase("authored")]
        [TestCase("duplicate")]
        [TestCase("malformed-passcode")]
        [TestCase("passcode-space")]
        [TestCase("extra-space")]
        [TestCase("line-endings")]
        public void NonallowlistedSettingsChangesAreRejected(string change)
        {
            string value = Projected();
            if (change == "authored") value = value.Replace("FixtureOnly", "DifferentProduct");
            if (change == "duplicate") value += "  ps4Passcode:\n";
            if (change == "malformed-passcode") value = value.Replace("0123456789ABCDEF0123456789ABCDEF", "not-generated");
            if (change == "passcode-space") value = value.Replace("0123456789ABCDEF0123456789ABCDEF", "");
            if (change == "extra-space") value = value.Replace("ps4NPTitleSecret: \n", "ps4NPTitleSecret:  \n");
            if (change == "line-endings") value = value.Replace("\n", "\r\n");
            Assert.Throws<InvalidDataException>(() => Call("ValidateSettingsProjection", Utf8.GetBytes(Canonical), Utf8.GetBytes(value)));
        }

        [Test]
        public void ARealNonemptyCanonicalValueCannotBeScrubbed()
        {
            byte[] baseline = Utf8.GetBytes(Canonical.Replace("ps4NPTitleSecret:\n", "ps4NPTitleSecret: fixture-value\n"));
            Assert.Throws<InvalidDataException>(() => Call("ValidateSettingsProjection", baseline, baseline));
        }

        [Test]
        public void SuccessfulFixtureTransactionBindsActualBytesAndRestoresOnlyKnownProjections()
        {
            File.WriteAllText(SettingsPath, Projected(), Utf8);
            Write("ProjectSettings/AudioManager.asset", "Explicit generated-settings fixture.\n");
            object scope = Begin();
            using ((IDisposable)scope)
            {
                Assert.AreEqual(Canonical, File.ReadAllText(SettingsPath));
                Assert.Throws<InvalidOperationException>(() => Property(scope, "InputManifestSha256"));
                File.WriteAllText(SettingsPath, Projected(), Utf8);
                string hash = (string)Invoke(scope, "Complete");
                string evidence = Property(scope, "EvidenceDirectory");
                string manifest = Path.Combine(evidence, "input-manifest.json");
                Assert.AreEqual(Digest(manifest), hash);
                Assert.AreEqual(hash, Property(scope, "InputManifestSha256"));
                Assert.AreEqual(Digest(Path.Combine(evidence, "receipt.json")), Property(scope, "ReceiptSha256"));
                string inventory = File.ReadAllText(manifest);
                StringAssert.Contains(Digest(Path.Combine(project, PrivatePath)), inventory);
                StringAssert.Contains(PrivatePath + ".meta", inventory);
                StringAssert.Contains("ProjectSettings/AudioManager.asset", inventory);
                string receipt = File.ReadAllText(Path.Combine(evidence, "receipt.json"));
                StringAssert.Contains("\"status\": \"inputs-verified\"", receipt);
                StringAssert.Contains("\"windowsRuntimeVerified\": false", receipt);
                StringAssert.Contains("\"steamReadbackVerified\": false", receipt);
                Assert.AreEqual(Canonical, File.ReadAllText(SettingsPath));
                Assert.IsEmpty(Git("status --porcelain --untracked-files=no").Trim());
            }
        }

        [TestCase("changed")]
        [TestCase("missing")]
        [TestCase("extra-ignored")]
        [TestCase("generated-settings")]
        public void PostbuildInputDriftCannotProduceVerifiedDigests(string change)
        {
            Write("ProjectSettings/AudioManager.asset", "Before fixture settings.\n");
            object scope = Begin();
            using ((IDisposable)scope)
            {
                if (change == "changed") Write(PrivatePath, "Changed actual fixture bytes.\n");
                if (change == "missing") File.Delete(Path.Combine(project, PrivatePath));
                if (change == "extra-ignored") Write("Assets/PrivateFixture/unlisted.asset", "This ignored file must still be inspected.\n");
                if (change == "generated-settings") Write("ProjectSettings/AudioManager.asset", "Changed fixture settings.\n");
                Assert.Throws<InvalidDataException>(() => Invoke(scope, "Complete"));
                Assert.Throws<InvalidOperationException>(() => Property(scope, "InputManifestSha256"));
                StringAssert.Contains("\"status\": \"failed\"", File.ReadAllText(Path.Combine(Property(scope, "EvidenceDirectory"), "receipt.json")));
            }
        }

        [TestCase("Assets/UndeclaredFixture.cs")]
        [TestCase("Packages/UnknownFixture.json")]
        [TestCase("ProjectSettings/UnknownFixture.asset")]
        [TestCase("Assets/PrivateFixture/hidden-unlisted.asset")]
        public void UndeclaredInputsAreRejectedEvenWhenGitIgnoresThem(string path)
        {
            Write(path, "Explicit undeclared fixture.\n");
            Assert.Throws<InvalidDataException>(() => Begin());
        }

        [Test]
        public void AChangedTrackedSourceIsPreservedForInspection()
        {
            object scope = Begin();
            using ((IDisposable)scope)
            {
                Write("Assets/TrackedFixture.txt", "Authored change must remain visible.\n");
                Assert.Throws<InvalidDataException>(() => Invoke(scope, "Complete"));
                Assert.AreEqual("Authored change must remain visible.\n", File.ReadAllText(Path.Combine(project, "Assets/TrackedFixture.txt")));
            }
        }

        [Test]
        public void AbortedScopeRestoresKnownSerializationButNeverVerifiesInputs()
        {
            object scope = Begin();
            string evidence = Property(scope, "EvidenceDirectory");
            File.WriteAllText(SettingsPath, Projected(), Utf8);
            ((IDisposable)scope).Dispose();
            Assert.AreEqual(Canonical, File.ReadAllText(SettingsPath));
            Assert.Throws<InvalidOperationException>(() => Property(scope, "ReceiptSha256"));
            StringAssert.Contains("\"status\": \"aborted\"", File.ReadAllText(Path.Combine(evidence, "receipt.json")));
        }

        [TestCase("Assets/../escape\0")]
        [TestCase(PrivatePath + "\0" + PrivatePath + "\0")]
        [TestCase(PrivatePath)]
        public void TheExternalDeclarationMustBeCanonicalAndUnambiguous(string contents)
        {
            File.WriteAllText(list, contents, Utf8);
            Assert.Throws<InvalidDataException>(() => Begin());
        }

        private void Write(string relative, string text)
        {
            string path = Path.Combine(project, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Utf8);
        }
        private string Git(string arguments)
        {
            using (var process = Process.Start(new ProcessStartInfo("git", arguments) {
                WorkingDirectory = project, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            }))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(30000)) { process.Kill(); Assert.Fail("Fixture Git command timed out."); }
                Assert.AreEqual(0, process.ExitCode, error.GetAwaiter().GetResult());
                return output.GetAwaiter().GetResult();
            }
        }
        private static string Digest(string path)
        {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }
    }
}
