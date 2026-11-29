using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Fadenwerk.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace AshenCrypt.ArtForge.Tests
{
    public class BauConditionDispatcherTests
    {
        [Serializable] class Layout { public string area = "", previewCondition = ""; public int revision = -1; }
        [Serializable] class State { public string previewArea = ""; }

        static Layout Read(string area)
        {
            var response = FadenwerkAuthoringBridge.Extension("GET", "layout", null,
                new Dictionary<string, string> { { "area", area } });
            Assert.AreEqual(200, response.status);
            return JsonUtility.FromJson<Layout>(Encoding.UTF8.GetString(response.body));
        }

        static FadenwerkExtensionReply Select(string area, int revision, string condition)
        {
            string body = "{\"area\":\"" + area + "\",\"key\":\"" + condition + "\",\"revision\":" +
                revision.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
            return FadenwerkAuthoringBridge.Extension("POST", "condition/preview", body, null);
        }

        static Transform VisibleOverlay(string name)
        {
            return Resources.FindObjectsOfTypeAll<Transform>().SingleOrDefault(t => t.name == name &&
                t.gameObject.scene.IsValid() && t.gameObject.activeInHierarchy && t.parent != null &&
                t.parent.name.StartsWith("Bau-Modus Vorschau · ", StringComparison.Ordinal));
        }

        [TestCase("muehle")]
        [TestCase("aschestrasse")]
        public void EditorReturnsVisibleConditionAfterSuccessfulAndRejectedPreviews(string area)
        {
            var dispatcher = FadenwerkAuthoringBridge.Extension;
            Assert.AreEqual("BauModusBridge", dispatcher.Method.DeclaringType.Name);
            var previous = JsonUtility.FromJson<State>(Encoding.UTF8.GetString(dispatcher("GET", "state", null, null).body));
            var previousLayout = string.IsNullOrEmpty(previous.previewArea) ? null : Read(previous.previewArea);
            string file = Path.Combine(Application.dataPath, "Resources", "ARE", "BuildLayouts", area + ".json");
            byte[] sourcePlan = File.ReadAllBytes(file);
            int revision = Read(area).revision;
            try
            {
                foreach (var choice in new[] { "Ruined", "Contested", "Secured" })
                {
                    var reply = Select(area, revision, choice);
                    Assert.AreEqual(200, reply.status, Encoding.UTF8.GetString(reply.body));
                    Assert.AreEqual(choice, JsonUtility.FromJson<Layout>(Encoding.UTF8.GetString(reply.body)).previewCondition);
                    var overlay = VisibleOverlay(choice);
                    Assert.IsNotNull(overlay, choice);
                    Assert.IsNotEmpty(overlay.GetComponentsInChildren<Renderer>(), choice);
                    Assert.AreEqual(choice, Read(area).previewCondition);
                }
                Assert.AreEqual(409, Select(area, revision - 1, "Ruined").status);
                Assert.IsNotNull(VisibleOverlay("Secured"));
                Assert.AreEqual("Secured", Read(area).previewCondition);
                Assert.AreEqual(200, Select(area, revision, "").status);
                Assert.IsNull(VisibleOverlay("Secured"));
                Assert.AreEqual("", Read(area).previewCondition);
                CollectionAssert.AreEqual(sourcePlan, File.ReadAllBytes(file));
                Assert.AreEqual(revision, Read(area).revision);
            }
            finally
            {
                if (previousLayout == null)
                    dispatcher.Method.DeclaringType.GetMethod("HidePreview").Invoke(null, null);
                else
                {
                    var body = "{\"area\":\"" + previousLayout.area + "\"}";
                    Assert.AreEqual(200, dispatcher("POST", "preview", body, null).status);
                    if (!string.IsNullOrEmpty(previousLayout.previewCondition))
                        Assert.AreEqual(200, Select(previousLayout.area, previousLayout.revision, previousLayout.previewCondition).status);
                }
            }
        }
    }
}
