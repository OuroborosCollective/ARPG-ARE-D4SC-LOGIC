using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// Play 1.0.12 Fehlerbericht (2026-12-17, SM-X110): every start logged "Can't add component because class
    /// 'CapsuleCollider'/'SphereCollider' doesn't exist!" from GameObject.CreatePrimitive. The release build strips engine
    /// code (stripEngineCode) and nothing kept the collider classes that CreatePrimitive adds to its shapes.
    /// </summary>
    public sealed class EngineStrippingTests
    {
        [Test]
        public void LinkXmlKeepsEveryColliderThatCreatePrimitiveAdds()
        {
            string path = Path.Combine(Application.dataPath, "link.xml");
            Assert.IsTrue(File.Exists(path), "Assets/link.xml keeps engine classes the stripped release build needs");
            var kept = XDocument.Load(path).Descendants("assembly")
                .Where(a => (string)a.Attribute("fullname") == "UnityEngine.PhysicsModule")
                .SelectMany(a => a.Elements("type")).Select(t => (string)t.Attribute("fullname")).ToList();
            foreach (var collider in new[] { "UnityEngine.BoxCollider", "UnityEngine.SphereCollider", "UnityEngine.CapsuleCollider", "UnityEngine.MeshCollider" })
                CollectionAssert.Contains(kept, collider, collider + " survives engine stripping (CreatePrimitive adds it)");
        }
    }
}
