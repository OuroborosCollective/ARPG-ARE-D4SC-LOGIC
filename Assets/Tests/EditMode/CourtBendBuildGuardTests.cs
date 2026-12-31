using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    // Real Unity hierarchy, no licensed resource or importer writes required.
    public sealed class CourtBendBuildGuardTests
    {
        [Test]
        public void KnownCourtBendRejectsOnlyUnreviewedActiveDirectPilgrimParts()
        {
            var builder = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("AreArpg.EditorTools.AschenwachtCourtBuilder"))
                .SingleOrDefault(t => t != null);
            Assert.IsNotNull(builder);
            var guard = builder.GetMethod("RequireKnownRuntimeCourtBendParts", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(guard);
            var lawn = new GameObject("QA Glockenhof");
            try
            {
                GameObject Part(string name, bool active, Transform parent)
                {
                    var child = new GameObject(name);
                    child.transform.SetParent(parent, false);
                    child.SetActive(active);
                    return child;
                }

                foreach (string name in new[] {
                    "Pilgerweg_Halbstueck", "Pilgerweg_Kurve", "Pilgerweg_Abzweig",
                    "Pilgerweg_Gerade", "Gelaende_Glockenhof" })
                    Part(name, true, lawn.transform);
                var unknown = Part("Pilgerweg_Unreviewed", false, lawn.transform);
                var other = Part("NotPilgerweg_Unreviewed", true, lawn.transform);
                Part("pilgerweg_CaseDifference", true, lawn.transform);
                Part("Pilgerweg_Nested", true, other.transform);
                void Accept() => Assert.DoesNotThrow(() => guard.Invoke(null, new object[] { lawn.transform }));
                void Reject()
                {
                    var error = Assert.Throws<TargetInvocationException>(() =>
                        guard.Invoke(null, new object[] { lawn.transform }));
                    Assert.IsInstanceOf<InvalidDataException>(error.InnerException);
                    StringAssert.Contains(unknown.name, error.InnerException.Message);
                    Assert.IsTrue(unknown.activeSelf, "The read-only guard must not hide an unexpected part.");
                }

                Accept();
                unknown.SetActive(true);
                Reject();
                lawn.SetActive(false);
                Assert.IsFalse(unknown.activeInHierarchy);
                Reject(); // LoadCourtBend clones an activeSelf piece independently.
                unknown.SetActive(false);
                Accept();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(lawn);
            }
        }
    }
}
