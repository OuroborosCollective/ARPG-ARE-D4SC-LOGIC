using System;
using System.Collections;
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
        private string root, project, sdk, candidate, config;

        private static Type Adapter()
        {
            Type result = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType("AreArpg.EditorTools.SteamPlaytestUpload"))
                .FirstOrDefault(type => type != null);
            Assert.IsNotNull(result, "Steam Playtest editor adapter is missing.");
            return result;
        }

        private static object Call(string method, params object[] arguments)
        {
            try { return Adapter().GetMethod(method, BindingFlags.Public | BindingFlags.Static).Invoke(null, arguments); }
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
        public void ReportDestinationsCannotBeDirectories()
        {
            Directory.CreateDirectory(Path.Combine(candidate, "upload-attempt.json"));
            Assert.Throws<InvalidDataException>(() => Call("ValidateCandidateDirectory", candidate));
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
