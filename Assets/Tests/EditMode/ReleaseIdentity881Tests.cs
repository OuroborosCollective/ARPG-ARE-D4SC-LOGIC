using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    public sealed class ReleaseIdentity881Tests
    {
        private static string Parse(string stamp, string unknown)
        {
            // Exercise the runtime's actual boundary without making it public for tests.
            var type = typeof(ArenaRuntime).Assembly.GetType("AreArpg.UnityClient.BuildIdentity", true);
            var parse = type.GetMethod("Parse", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(parse);
            return (string)parse.Invoke(null, new object[] { stamp, unknown });
        }

        [Test]
        public void Issue881CanonicalResourceMirrorPreservesExactPublicId()
        {
            // Public format vectors only. No private manifest or checkout ID in test assets.
            foreach (string id in new[] { "ac1-0123456789abcdef", "ac1-0000000000000000", "ac1-ffffffffffffffff" })
            {
                Assert.AreEqual(id, Parse(id, "unbekannt"));
                Assert.AreEqual(id, Parse(id, "unknown"));
            }
        }

        [Test]
        public void Issue881OnlySixteenLowercaseHexDigitsFollowTheExactPrefix()
        {
            foreach (string bad in new[]
            {
                null, "", "Editor", "ac1-", "0123456789abcdef", "AC1-0123456789abcdef", "ac2-0123456789abcdef",
                "ac1-0123456789abcde", "ac1-0123456789abcdef0", "ac1-0123456789abcdeg", "ac1-0123456789abcdeF",
                "ac1-0123456789abcde\uFF10", "ac1-0123456789abcde\0", "ac1-0123456789abcde\u200B",
                " ac1-0123456789abcdef", "ac1-0123456789abcdef ", "ac1-0123456789abcdef\n",
                "ac1-0123456789abcdef\r\n", "ac1-0123456789abcdef / 7", "ac1-0123456789abcdef\n01234567 / 7",
                "{\"build_id\":\"ac1-0123456789abcdef\"}", "ABCD1234 / 7", "01234567 / 0", "01234567 / 001"
            })
            {
                Assert.AreEqual("unbekannt", Parse(bad, "unbekannt"));
                Assert.AreEqual("unknown", Parse(bad, "unknown"));
            }
        }

        [Test]
        public void Issue881OlderValidVersionedResourcesRetainTheirOwnIdentity()
        {
            Assert.AreEqual("89abcdef / 7", Parse("89abcdef / 7", "unbekannt"));
            Assert.AreEqual("89abcdef / 7", Parse("89abcdef / 7\r\n", "unknown"));
            Assert.AreEqual("12345678 / 2147483647", Parse("12345678 / 2147483647", "unknown"));
            Assert.AreEqual("unbekannt / 5", Parse("unbekannt / 5", "unbekannt"));
            Assert.AreEqual("unknown / 5", Parse("unbekannt / 5", "unknown"));
        }
    }
}
