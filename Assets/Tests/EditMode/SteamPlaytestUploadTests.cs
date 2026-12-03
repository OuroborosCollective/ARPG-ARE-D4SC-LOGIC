using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace AreArpg.EditMode.Tests
{
    /// <summary>Input-validation fixtures and a real local subprocess. No Steam runtime is simulated.</summary>
    public sealed class SteamPlaytestUploadTests
    {
        private string root, project, sdk, candidate, config, directoryLink;

        private static Type Adapter()
        {
            Type result = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("AreArpg.EditorTools.SteamPlaytestUpload"))
                .FirstOrDefault(type => type != null);
            Assert.IsNotNull(result, "Steam Playtest editor adapter is missing.");
            return result;
        }

        private static object Call(string method, params object[] arguments)
        {
            try { return Adapter().GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, arguments); }
            catch (TargetInvocationException error)
            {
                ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
        }

        [SetUp]
        public void CreateInputValidationFixture()
        {
            root = Path.Combine(Path.GetTempPath(), "ashen-steam-input-tests-" + Guid.NewGuid().ToString("N"));
            project = Path.Combine(root, "project");
            sdk = Path.Combine(root, "external-sdk");
            candidate = Path.Combine(project, "Builds", "Windows64", new string('a', 40));
            config = Path.Combine(root, "steam.json");
            Directory.CreateDirectory(sdk);
            Directory.CreateDirectory(Path.Combine(candidate, "player", "AshenCrypt_Data"));
            foreach (string file in new[] { "build-report.json", "manifest.json", "player/AshenCrypt.exe", "player/UnityPlayer.dll" })
                File.WriteAllText(Path.Combine(candidate, file), "SYNTHETIC INPUT VALIDATION FIXTURE — not a player or runtime receipt");
            WriteConfig();
        }

        [TearDown]
        public void RemoveInputValidationFixture()
        {
            if (directoryLink != null && Directory.Exists(directoryLink)) Directory.Delete(directoryLink);
            directoryLink = null;
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static string JsonString(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        private void WriteConfig(string app = "123", string depot = "456", string path = null, string user = "fixture_build_user", string extra = "")
        {
            File.WriteAllText(config, "{\"playtestAppId\":" + app + ",\"windowsDepotId\":" + depot +
                ",\"sdkPath\":" + JsonString(path ?? sdk) + ",\"buildUsername\":" + JsonString(user) + extra + "}");
        }

        [Test]
        public void ExternalNonsecretConfigurationIsAcceptedWithoutAuthenticating()
        {
            object parsed = Call("ReadConfiguration", config, project, candidate);
            Assert.AreEqual(123, parsed.GetType().GetProperty("PlaytestAppId").GetValue(parsed));
            Assert.AreEqual(456, parsed.GetType().GetProperty("WindowsDepotId").GetValue(parsed));
            Assert.AreEqual(sdk, parsed.GetType().GetProperty("SdkPath").GetValue(parsed));
        }

        [TestCase("0")]
        [TestCase("-1")]
        [TestCase("2147483648")]
        [TestCase("1.5")]
        [TestCase("\"123\"")]
        public void InvalidAppOrDepotIdsAreRefused(string id)
        {
            WriteConfig(app: id);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
            WriteConfig(depot: id);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
        }

        [TestCase(",\"password\":\"synthetic-not-a-secret\"")]
        [TestCase(",\"token\":\"synthetic-not-a-secret\"")]
        [TestCase(",\"playtestAppId\":789")]
        public void UnknownSecretsAndDuplicatePropertiesAreRefused(string extra)
        {
            WriteConfig(extra: extra);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
        }

        [Test]
        public void CredentialsAndConfigurationCannotBeStoredInTheRepositoryOrCandidate()
        {
            string internalConfig = Path.Combine(project, "steam.json");
            File.Copy(config, internalConfig);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", internalConfig, project, candidate));
            WriteConfig(path: candidate);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
            WriteConfig(path: project);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
            WriteConfig(path: root);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
        }

        [TestCase("relative-sdk")]
        [TestCase("")]
        public void SdkPathMustBeAbsolute(string path)
        {
            WriteConfig(path: path);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
        }

        [TestCase("user\" +quit")]
        [TestCase("user name")]
        [TestCase("+run_app_build")]
        public void SteamAccountCannotInjectSteamcmdArguments(string username)
        {
            WriteConfig(user: username);
            Assert.Throws<InvalidDataException>(() => Call("ReadConfiguration", config, project, candidate));
        }

        [TestCase("manifest.json")]
        [TestCase("build-report.json")]
        [TestCase("player/AshenCrypt.exe")]
        [TestCase("player/UnityPlayer.dll")]
        public void MissingCandidateInputsStopBeforeAnySteamOperation(string missing)
        {
            File.Delete(Path.Combine(candidate, missing));
            Assert.Throws<InvalidDataException>(() => Call("ValidateCandidateDirectory", candidate));
        }

        [Test]
        public void PlayerDataDirectoryAndFullCommitIdentityAreRequired()
        {
            Directory.Delete(Path.Combine(candidate, "player", "AshenCrypt_Data"));
            Assert.Throws<InvalidDataException>(() => Call("ValidateCandidateDirectory", candidate));
            Assert.Throws<InvalidDataException>(() => Call("ValidateSourceSha", "abcdef1"));
            Assert.Throws<InvalidDataException>(() => Call("ValidateSourceSha", new string('g', 40)));
            Assert.AreEqual(new string('a', 40), Call("ValidateSourceSha", new string('a', 40)));
        }

        [Test]
        public void AttemptRootCannotBeAFile()
        {
            string retained = Path.Combine(candidate, "attempts");
            File.WriteAllText(retained, "FILE SYSTEM FIXTURE — retain these bytes");
            Assert.Throws<InvalidDataException>(() => Call("ReserveAttemptDirectory", candidate, Guid.NewGuid().ToString("N")));
            Assert.AreEqual("FILE SYSTEM FIXTURE — retain these bytes", File.ReadAllText(retained));
        }

        [Test]
        public void SeparateAttemptDirectoriesPreservePreviousAndLegacyEvidence()
        {
            byte[] legacy = Encoding.UTF8.GetBytes("LEGACY FILE SYSTEM FIXTURE — no Steam result");
            foreach (string name in new[] { "upload-attempt.json", "upload-report.txt" })
                File.WriteAllBytes(Path.Combine(candidate, name), legacy);

            string first = (string)Call("ReserveAttemptDirectory", candidate, Guid.NewGuid().ToString("N"));
            WriteFixtureAttempt(first, "first");
            byte[] firstAttempt = File.ReadAllBytes(Path.Combine(first, "upload-attempt.json"));
            byte[] firstReport = File.ReadAllBytes(Path.Combine(first, "upload-report.txt"));
            string second = (string)Call("ReserveAttemptDirectory", candidate, Guid.NewGuid().ToString("N"));
            WriteFixtureAttempt(second, "second");

            Assert.AreNotEqual(first, second);
            foreach (string path in new[] { first, second })
            {
                Assert.AreEqual(Path.Combine(candidate, "attempts"), Path.GetDirectoryName(path));
                Assert.IsTrue(Guid.TryParseExact(Path.GetFileName(path), "N", out _));
            }
            Assert.AreEqual(2, Directory.GetDirectories(Path.Combine(candidate, "attempts")).Length);
            CollectionAssert.AreEqual(firstAttempt, File.ReadAllBytes(Path.Combine(first, "upload-attempt.json")));
            CollectionAssert.AreEqual(firstReport, File.ReadAllBytes(Path.Combine(first, "upload-report.txt")));
            foreach (string name in new[] { "upload-attempt.json", "upload-report.txt" })
                CollectionAssert.AreEqual(legacy, File.ReadAllBytes(Path.Combine(candidate, name)));
            Assert.IsFalse(Directory.Exists(Path.Combine(candidate, "player", "attempts")));
        }

        [Test]
        public void AttemptDirectoryAndFileCollisionsCannotBeReused()
        {
            string id = Guid.NewGuid().ToString("N");
            string first = (string)Call("ReserveAttemptDirectory", candidate, id);
            Assert.Throws<IOException>(() => Call("ReserveAttemptDirectory", candidate, id));
            CollectionAssert.AreEqual(new[] { Path.Combine(first, "attempt.reservation") }, Directory.GetFileSystemEntries(first));

            string occupiedId = Guid.NewGuid().ToString("N");
            string occupied = Path.Combine(candidate, "attempts", occupiedId);
            File.WriteAllText(occupied, "FILE SYSTEM FIXTURE — preserve collision");
            Assert.Throws<IOException>(() => Call("ReserveAttemptDirectory", candidate, occupiedId));
            Assert.AreEqual("FILE SYSTEM FIXTURE — preserve collision", File.ReadAllText(occupied));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AttemptRootAndAttemptDirectoryRejectLinks(bool linkAtAttempt)
        {
            string target = Path.Combine(root, "retained-link-target");
            Directory.CreateDirectory(target);
            string retained = Path.Combine(target, "keep.txt");
            File.WriteAllText(retained, "FILE SYSTEM FIXTURE — preserve linked target");
            string id = Guid.NewGuid().ToString("N");
            string attempts = Path.Combine(candidate, "attempts");
            if (linkAtAttempt) Directory.CreateDirectory(attempts);
            directoryLink = linkAtAttempt ? Path.Combine(attempts, id) : attempts;
            CreateDirectoryLink(target, directoryLink);

            Assert.Throws<InvalidDataException>(() => Call("ReserveAttemptDirectory", candidate, id));
            CollectionAssert.AreEqual(new[] { retained }, Directory.GetFileSystemEntries(target));
            Assert.AreEqual("FILE SYSTEM FIXTURE — preserve linked target", File.ReadAllText(retained));
        }

        private static void WriteFixtureAttempt(string directory, string label)
        {
            Type type = Adapter().GetNestedType("Attempt", BindingFlags.NonPublic);
            object state = Activator.CreateInstance(type, true);
            type.GetField("status").SetValue(state, "file-system-fixture-only-" + label);
            Call("WriteAttempt", directory, state);
            Call("WriteReport", directory, "FILE SYSTEM FIXTURE " + label + " — no Steam request or result", null);
        }

        private static void CreateDirectoryLink(string target, string link)
        {
            // Exercise a real junction/symlink. The fixture never contacts Steam or runs a player.
            foreach (string path in new[] { target, link })
                Assert.That(path.IndexOfAny(new[] { '"', '\r', '\n', '%', '!' }), Is.EqualTo(-1));
            bool windows = UnityEngine.Application.platform == UnityEngine.RuntimePlatform.WindowsEditor;
            var start = new ProcessStartInfo(windows ? "cmd.exe" : "/bin/ln",
                windows ? "/c mklink /J \"" + link + "\" \"" + target + "\"" : "-s \"" + target + "\" \"" + link + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var process = Process.Start(start))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(10000)) { process.Kill(); Assert.Fail("Fixture link creation timed out."); }
                Assert.AreEqual(0, process.ExitCode, output.GetAwaiter().GetResult() + error.GetAwaiter().GetResult());
            }
            Assert.IsTrue((new DirectoryInfo(link).Attributes & FileAttributes.ReparsePoint) != 0);
        }

        [UnityTest]
        public IEnumerator NativeProcessKeepsArgumentBoundariesAndShellCharactersLiteral()
        {
            string[] values = { "", "space in path", "a\"b", "single'quote", "trailing\\", "a\\\\b", "$(not_a_command)", "`not_a_command`", "a&b;c" };
            const string script = "import sys,base64;print('\\n'.join(base64.b64encode(x.encode()).decode() for x in sys.argv[1:]),end='')";
            string[] arguments = new[] { "-c", script }.Concat(values).ToArray();
            var operation = (Task<string>)Call("RunProcessChecked", (string)Call("PythonExecutable"), root, arguments);
            while (!operation.IsCompleted) yield return null;
            Assert.IsFalse(operation.IsFaulted, operation.Exception?.ToString());
            Assert.AreEqual(string.Join("\n", values.Select(value => Convert.ToBase64String(Encoding.UTF8.GetBytes(value)))), operation.Result);
        }
    }
}
