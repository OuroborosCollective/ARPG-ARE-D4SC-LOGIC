using System.Reflection;
using AreArpg.UnityClient;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The hunter's whereabouts in the companion panel ("Aufenthaltsort: …") name the area he waits in. Area 2 is the village
    /// of the Aschengrenze (EntryAct 2); Immergrün is the far city (area 14), where the hunter never goes.
    /// </summary>
    public sealed class CompanionAreaNameTests
    {
        private static string AreaName(int area) =>
            (string)typeof(ArenaRuntime).GetMethod("CompanionAreaName", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { area });

        [Test]
        public void TheVillageIsTheAschengrenzeNotImmergruen()
        {
            Assert.AreEqual("Die Aschengrenze", AreaName(2));
            for (int area = 0; area < 14; area++)
                StringAssert.DoesNotContain("Immergrün", AreaName(area), "Area " + area + " is not the city of Immergrün");
        }
    }
}
