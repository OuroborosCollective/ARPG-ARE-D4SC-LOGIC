using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Play 1.0.3 (owner 2026-12-10): Immergrün is held back until it is rebuilt green. The road's end names the city and
    /// says it opens soon; once the city is in the game the sign shows the long road and, at night, the shut gate.
    /// </summary>
    public sealed class ImmergruenSignTests
    {
        private static string Sign(bool open, bool gate) =>
            (string)typeof(ArenaRuntime).GetMethod("OnwardSignText", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(bool), typeof(bool) }, null).Invoke(null, new object[] { open, gate });

        [Test]
        public void TheRoadsEndSaysImmergruenOpensSoonWhileTheCityIsClosed()
        {
            StringAssert.Contains("Immergrün", Sign(false, true));
            StringAssert.Contains("Bald geöffnet", Sign(false, true));
            Assert.AreEqual("Lange Straße nach Immergrün", Sign(true, true));
            StringAssert.Contains("geschlossen", Sign(true, false));
        }
    }
}
