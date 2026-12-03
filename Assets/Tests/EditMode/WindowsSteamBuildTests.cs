using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Real editor guard calls with temporary filesystem fixtures. These tests do not create or run a Windows player,
    /// authenticate to Steam, or turn their fixture revision into build/runtime evidence.
    /// </summary>
    public sealed class WindowsSteamBuildTests
    {
        private const string Revision = "83dca5d6aac78a9f84f1f24bf02552db9e77f03d";
        private string _temporary;
        private string _link;

        private static object Call(string method, params object[] arguments)
        {
            Type type = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType("AreArpg.EditorTools.WindowsSteamBuild");
                if (type != null) break;
            }
            Assert.IsNotNull(type, "The Windows build editor entry point must be present.");
            MethodInfo target = type.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(target, "Missing Windows build guard: " + method);
            try { return target.Invoke(null, arguments); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
        }

        [SetUp]
        public void CreateFixture()
        {
            _temporary = Path.Combine(Path.GetTempPath(), "ashen-windows-guards-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_temporary);
        }

        [TearDown]
        public void RemoveFixture()
        {
            // Unlink first: the linked target must never be treated as recursive fixture ownership.
            if (_link != null && Directory.Exists(_link)) Directory.Delete(_link);
            if (_temporary != null && Directory.Exists(_temporary)) Directory.Delete(_temporary, true);
            _link = null;
        }

        [Test]
        public void Windows64MonoKeepsTheExistingPlayerSaveIdentity()
        {
            Assert.DoesNotThrow(() => Call("ValidateProfile", BuildTarget.StandaloneWindows64,
                ScriptingImplementation.Mono2x, "OuroborosCollective", "ARE Ashen Crypt"));
        }

        [TestCase(BuildTarget.Android)]
        [TestCase(BuildTarget.StandaloneWindows)]
        [TestCase(BuildTarget.StandaloneLinux64)]
        public void OtherTargetsCannotEnterTheWindows64Profile(BuildTarget target)
        {
            Assert.Throws<InvalidOperationException>(() => Call("ValidateProfile", target,
                ScriptingImplementation.Mono2x, "OuroborosCollective", "ARE Ashen Crypt"));
        }

        [Test]
        public void UnverifiedIl2CppCannotSilentlyReplaceMono()
        {
            Assert.Throws<InvalidOperationException>(() => Call("ValidateProfile", BuildTarget.StandaloneWindows64,
                ScriptingImplementation.IL2CPP, "OuroborosCollective", "ARE Ashen Crypt"));
        }

        [TestCase("OtherCompany", "ARE Ashen Crypt")]
        [TestCase("OuroborosCollective", "Ashen Crypt Playtest")]
        [TestCase("ouroboroscollective", "ARE Ashen Crypt")]
        public void ProfileRejectsAChangedPlayerSaveIdentity(string company, string product)
        {
            Assert.Throws<InvalidOperationException>(() => Call("ValidateProfile", BuildTarget.StandaloneWindows64,
                ScriptingImplementation.Mono2x, company, product));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("83dca5d6")]
        [TestCase("main")]
        [TestCase("83DCA5D6AAC78A9F84F1F24BF02552DB9E77F03D")]
        [TestCase("g3dca5d6aac78a9f84f1f24bf02552db9e77f03d")]
        [TestCase(Revision + "0")]
        [TestCase(Revision + "\n")]
        [TestCase(Revision + "\r\n")]
        [TestCase(" " + Revision)]
        public void RevisionMustBeExactlyOneFullLowercaseCommit(string revision)
        {
            Assert.Throws<InvalidDataException>(() => Call("ValidateRevision", new object[] { revision }));
        }

        [Test]
        public void CandidateDefaultsToItsOwnRevisionDirectoryWithoutCreatingIt()
        {
            var result = (string)Call("CandidateDirectory", _temporary, Revision, null);
            Assert.AreEqual(Path.Combine(_temporary, "Builds", "Windows64", Revision), result);
            Assert.IsFalse(Directory.Exists(result), "Resolving the candidate path must not reserve or overwrite it.");
        }

        [Test]
        public void CandidateRejectsRelativePathsAndTheProjectRoot()
        {
            Assert.Throws<InvalidDataException>(() => Call("CandidateDirectory", _temporary, Revision, "relative-output"));
            Assert.Throws<InvalidDataException>(() => Call("CandidateDirectory", _temporary, Revision, _temporary));
            Assert.Throws<InvalidDataException>(() => Call("CandidateDirectory", _temporary, Revision,
                _temporary + Path.DirectorySeparatorChar));
        }

        [TestCase("Assets")]
        [TestCase("Packages")]
        [TestCase("ProjectSettings")]
        public void UnitySourceDirectoriesCannotBecomePlayerOutput(string inputFolder)
        {
            Assert.Throws<InvalidDataException>(() => Call("CandidateDirectory", _temporary, Revision,
                Path.Combine(_temporary, inputFolder, "candidate")));
            Assert.IsFalse(Directory.Exists(Path.Combine(_temporary, inputFolder)));
        }

        [Test]
        public void ASiblingWithTheSameProjectPrefixRemainsAValidExternalCandidate()
        {
            string sibling = _temporary + "-external-candidate";
            Assert.AreEqual(sibling, Call("CandidateDirectory", _temporary, Revision, sibling));
            Assert.IsFalse(Directory.Exists(sibling));
        }

        [Test]
        public void EmptyAndNewCandidateDirectoriesCanBeReserved()
        {
            string candidate = Path.Combine(_temporary, "candidate");
            Call("ReserveCandidate", candidate);
            Assert.IsTrue(Directory.Exists(candidate));
            Assert.DoesNotThrow(() => Call("ReserveCandidate", candidate));
            Assert.IsEmpty(Directory.GetFileSystemEntries(candidate));
        }

        [Test]
        public void ExistingCandidateFilesAndSubdirectoriesArePreserved()
        {
            string candidate = Path.Combine(_temporary, "candidate");
            Directory.CreateDirectory(candidate);
            string player = Path.Combine(candidate, "player");
            Directory.CreateDirectory(player);
            string retained = Path.Combine(player, "existing-build.bin");
            byte[] original = { 1, 7, 42, 255 };
            File.WriteAllBytes(retained, original);

            Assert.Throws<IOException>(() => Call("ReserveCandidate", candidate));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(retained));
            Assert.Throws<IOException>(() => Call("ReserveCandidate", retained));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(retained));
        }

        [Test]
        public void CandidateRejectsAnExistingDirectoryLinkAndItsChildren()
        {
            string project = Path.Combine(_temporary, "project");
            string target = Path.Combine(_temporary, "retained-target");
            Directory.CreateDirectory(project);
            Directory.CreateDirectory(target);
            string retained = Path.Combine(target, "keep.txt");
            File.WriteAllText(retained, "fixture bytes to preserve");
            _link = Path.Combine(_temporary, "linked-candidate");
            CreateDirectoryLink(target, _link);

            Assert.Throws<InvalidDataException>(() => Call("CandidateDirectory", project, Revision, _link));
            Assert.Throws<InvalidDataException>(() => Call("CandidateDirectory", project, Revision,
                Path.Combine(_link, "not-created")));
            Assert.AreEqual("fixture bytes to preserve", File.ReadAllText(retained));
            Assert.IsFalse(Directory.Exists(Path.Combine(target, "not-created")));
        }

        private static void CreateDirectoryLink(string target, string link)
        {
            // A Windows junction needs no developer-mode symlink permission. Unix uses an actual directory symlink.
            // Both paths are generated fixtures; reject shell metacharacters before the Windows cmd invocation.
            foreach (string path in new[] { target, link })
                Assert.That(path.IndexOfAny(new[] { '"', '\r', '\n', '%', '!' }), Is.EqualTo(-1));
            bool windows = Application.platform == RuntimePlatform.WindowsEditor;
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
            Assert.IsTrue((new DirectoryInfo(link).Attributes & FileAttributes.ReparsePoint) != 0,
                "The fixture must exercise a real symlink or junction, not a regular directory.");
        }
    }
}
