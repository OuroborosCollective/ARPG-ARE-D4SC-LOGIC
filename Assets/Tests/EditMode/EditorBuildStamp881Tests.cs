using System;
using System.Linq;
using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    // #881. Only the public resource text crosses this boundary. Receipt
    // validation and verification of the finished package are separate gates.
    public sealed class EditorBuildStamp881Tests
    {
        private static string Format(string identity, int code)
        {
            var tools = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("AreArpg.EditorTools.ArpgBuildTools")).Single(t => t != null);
            var formatter = tools.GetMethod("BuildStampText", BindingFlags.Static | BindingFlags.NonPublic,
                null, new[] { typeof(string), typeof(int) }, null);
            Assert.IsNotNull(formatter);
            return (string)formatter.Invoke(null, new object[] { identity, code });
        }

        // Public format vectors from scripts/ci/build_identity.py::public_identity.
        // Test metadata only, never a private manifest or a real player's build ID.
        [TestCase("apk", "ac1-7eabded027c45c92")]
        [TestCase("aab", "ac1-f37fb491da9c24e1")]
        [TestCase("windows", "ac1-58bf3b920b7ab75f")]
        public void Issue881ResourceMirrorPreservesCanonicalPublicId(string profile, string publicId)
        {
            string mirror = Format(publicId, 7);
            Assert.AreEqual(publicId, mirror, profile + " resource must match the public JSON build_id byte for byte");
            var parser = typeof(ArenaRuntime).Assembly.GetType("AreArpg.UnityClient.BuildIdentity", true)
                .GetMethod("Parse", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(parser);
            Assert.AreEqual(publicId, parser.Invoke(null, new object[] { mirror, "unknown" }));
        }

        [Test]
        public void Issue881ACommitWithTrailingLineBreaksIsNotASourceIdentity()
        {
            foreach (var suffix in new[] { "\n", "\r", "\r\n", " ", "\0" })
                Assert.AreEqual("unbekannt / 7", Format("0123456789abcdef0123456789abcdef01234567" + suffix, 7));
        }

        [Test]
        public void Issue881AnEnvironmentSourceCannotClaimAReceipt()
        {
            var tools = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("AreArpg.EditorTools.ArpgBuildTools")).Single(t => t != null);
            var fromSource = tools.GetMethod("LegacySourceStamp", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(fromSource);
            foreach (var value in new[] { "ac1-7eabded027c45c92", "ac1-7eabded027c45c92\n", "f00dcafe\n" })
                Assert.AreEqual("unbekannt / 7", fromSource.Invoke(null, new object[] { value, 7 }));
            Assert.AreEqual("f00dcafe / 7", fromSource.Invoke(null, new object[] { "f00dcafe", 7 }));
        }

        [Test]
        public void Issue881ReceiptBindsEveryFieldAndRejectsAPrefixCollision()
        {
            const string digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            const string source = "e24f646f00112233445566778899aabbccddeeff";
            const string json = "{\"build_id\":\"ac1-0123456789abcdef\",\"manifest_sha256\":\"" + digest +
                "\",\"package\":\"com.example.arpg\",\"platform\":\"android\",\"profile\":\"private-apk\"," +
                "\"schema\":\"are.arpg.build-identity.v1\",\"source_commit_sha\":\"" + source +
                "\",\"unity_editor_version\":\"6000.6.8f1\",\"version_code\":71}\n";
            var tools = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("AreArpg.EditorTools.ArpgBuildTools")).Single(t => t != null);
            var read = tools.GetMethod("ReceiptStampText", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(read, "The editor cannot compare the complete public receipt to the target.");
            object[] Request(string text = json) => new object[] {
                text == null ? null : System.Text.Encoding.UTF8.GetBytes(text),
                digest, source, "android", "com.example.arpg", "private-apk", 71, "6000.6.8f1"
            };
            Assert.AreEqual("ac1-0123456789abcdef", read.Invoke(null, Request()));
            void Refuse(object[] args)
            {
                var error = Assert.Throws<TargetInvocationException>(() => read.Invoke(null, args));
                Assert.IsInstanceOf<System.IO.InvalidDataException>(error.InnerException);
            }
            foreach (var bad in new[] { null, "", json.TrimEnd(), json + "\n", "\uFEFF" + json,
                json.Replace("ac1-0", "ac1-f"), json.Replace("v1", "v2"),
                json.Replace("{", "{\"version_code\":71,"),
                json.Replace("}\n", ",\"input_path\":\"private\"}\n") })
                Refuse(Request(bad));
            object[] changes = { null, digest.Substring(0, 63) + "0", "0" + source.Substring(1),
                "windows", "com.example.arpg.direct", "private-aab", 72, "6000.6.9f1" };
            for (int i = 1; i < changes.Length; i++)
            {
                var values = Request();
                values[i] = changes[i];
                Refuse(values);
            }
            var invalid = Request(json.Replace("private-apk", "bad/profile"));
            invalid[5] = "bad/profile";
            Refuse(invalid);
        }

        [Test]
        public void Issue881LocalSourceFallbackDoesNotPromoteMalformedIds()
        {
            foreach (var value in new[] { null, "", "ac1-", "ac1-7eabded027c45c9", "ac1-7eabded027c45c920",
                "ac1-7eabded027c45c9F", "ac1-7eabded027c45c92\n", "ac1-7eabded027c45c92 / 7",
                "AC1-7eabded027c45c92", " ac1-7eabded027c45c92", "ac1-7eabded027c45c92 " })
                Assert.AreEqual("unbekannt / 7", Format(value, 7));
            Assert.AreEqual("01234567 / 7", Format("0123456789abcdef0123456789abcdef01234567", 7));
        }
    }
}
