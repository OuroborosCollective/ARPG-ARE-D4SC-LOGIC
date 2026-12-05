using System.Collections;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        [UnityTest]
        public IEnumerator VillageSkyProjectsCoreTicksWithoutWritingAnyRules()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory();
            Assert.IsTrue(Game.IsVillage, "The sky must appear only after entering the outdoor village");
            var material = (Material)typeof(ArenaRuntime).GetField("_worldSkyMaterial", Flags).GetValue(_runtime);
            Assert.IsNotNull(material, "The imported shader must create a real render material");
            typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags).Invoke(_runtime, null);
            Assert.AreSame(material, RenderSettings.skybox);
            Assert.AreEqual(CameraClearFlags.Skybox, Camera.main.clearFlags);
            float lightAtStart = material.GetFloat("_Daylight");
            Assert.That(lightAtStart, Is.EqualTo(0f), "A fresh save starts under the full moon");
            Vector3 firstMoon = material.GetVector("_MoonDirection");
            Assert.That(firstMoon.y, Is.InRange(.10f, .55f), "The full moon rises over the skyline");
            Assert.That(material.GetFloat("_MoonRadius"), Is.GreaterThan(.060f));
            var dayLight = GameObject.Find(ArenaRuntime.HeroLightName)?.GetComponent<Light>();
            Assert.That(dayLight != null && dayLight.enabled, Is.True, "The wanderer carries his light from the first outdoor step");
            yield return Capture("village-world-sky-moonrise.png");

            // Test fixture moves ONLY the persisted canonical Core clock, not wall time or frames.
            var forge = Game.Progression.Social.Forge;
            Assert.IsNotNull(forge);
            var counter = typeof(NpcForgeState).GetProperty("ProcessedTicks",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(counter);
            ulong original = forge.ProcessedTicks;
            try
            {
                counter.SetValue(forge, 7200UL);
                ulong before = Game.ComputeWorldHash();
                string checkpoint = Game.Progression.SaveString();
                typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags).Invoke(_runtime, null);
                Assert.That(material.GetFloat("_Daylight"), Is.EqualTo(0f));
                Vector3 highMoon = material.GetVector("_MoonDirection");
                float ExpectedHeight(ulong tick) => Mathf.Sin(ArenaRuntime.MoonElevationDegrees(2f * Mathf.PI * (WorldSkyClock.PhaseTicks(tick) / (float)WorldSkyClock.TicksPerDay)) * Mathf.Deg2Rad);
                Assert.That(firstMoon.y, Is.EqualTo(ExpectedHeight(original)).Within(.005f), "The arrival moon follows the saved Core tick");
                Assert.That(highMoon.y, Is.EqualTo(ExpectedHeight(7200UL)).Within(.005f), "Half an orbit later the moon follows the same tick");
                Assert.Greater(ExpectedHeight(7200UL), ExpectedHeight(0UL) + .15f, "The same moon climbs over the horizon");
                Assert.Greater(material.GetFloat("_StarAmount"), 0.5f);
                var nightLight = (Light)typeof(ArenaRuntime).GetField("_sun", Flags).GetValue(_runtime);
                Assert.Greater(Vector3.Dot(-nightLight.transform.forward, highMoon), .999f,
                    "At night the directional proxy must illuminate from the visible moon above the ground");
                Assert.That(material.GetFloat("_CloudPhase"), Is.EqualTo(Mathf.PI).Within(.001f),
                    "Cloud motion follows the same saved tick phase as the sun");
                // At night a light goes with the wanderer: one warm point light without shadows, at his shoulder,
                // on the side the player sees (owner decision 2026-11-24).
                var heroLight = GameObject.Find(ArenaRuntime.HeroLightName)?.GetComponent<Light>();
                Assert.IsNotNull(heroLight, "The wanderer carries a light at night");
                Assert.IsTrue(heroLight.enabled && heroLight.type == LightType.Point && heroLight.shadows == LightShadows.None);
                Assert.AreEqual(ArenaRuntime.HeroLightIntensity, heroLight.intensity, 1e-3f, "Full strength once the sky is dark");
                Assert.Greater(heroLight.color.r, heroLight.color.b, "A warm light against the cold moon");
                Vector3 offset = heroLight.transform.position - Find("Wanderer").transform.position;
                Assert.That(offset.y, Is.InRange(.3f, 1.5f), "The light hangs at the wanderer's shoulder");
                Assert.Less(new Vector2(offset.x, offset.z).magnitude, 1.6f, "The light stays with the wanderer");
                Vector3 toCamera = Camera.main.transform.position - Find("Wanderer").transform.position; toCamera.y = 0f;
                Assert.Greater(Vector3.Dot(new Vector3(offset.x, 0f, offset.z), toCamera.normalized), .5f, "The light stands on the side the player sees");
                Assert.AreEqual(before, Game.ComputeWorldHash(), "RenderSettings cannot write authoritative rules");
                Assert.AreEqual(checkpoint, Game.Progression.SaveString(), "Rendering cannot change a saved checkpoint");
                yield return Capture("village-world-sky-night.png");
                foreach (ulong twilightTick in new[] { 3600UL, 10800UL })
                {
                    counter.SetValue(forge, twilightTick);
                    ulong twilightHash = Game.ComputeWorldHash();
                    string twilightSave = Game.Progression.SaveString();
                    typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags).Invoke(_runtime, null);
                    Assert.That(material.GetFloat("_Daylight"), Is.EqualTo(0f), "Night must persist throughout the saved orbit");
                    Assert.That(material.GetFloat("_CloudPhase"), Is.EqualTo(twilightTick * (2f * Mathf.PI / WorldSkyClock.TicksPerDay)).Within(.001f));
                    Vector3 direction=material.GetVector("_MoonDirection");
                    Assert.Greater(Vector3.Dot(-nightLight.transform.forward,direction),.999f);
                    // Owner 2026-12-05: the full moon never sets and its light keeps lighting the world.
                    Assert.Greater(direction.y, Mathf.Sin(9f * Mathf.Deg2Rad), "The moon stays above the horizon all orbit");
                    Assert.Greater(nightLight.intensity, .8f, "The moonlight keeps lighting the world");
                    Assert.AreEqual(twilightHash, Game.ComputeWorldHash());
                    Assert.AreEqual(twilightSave, Game.Progression.SaveString());
                    yield return Capture(twilightTick == 3600UL
                        ? "village-world-sky-rising.png" : "village-world-sky-sinking.png");
                }
            }
            finally
            {
                counter.SetValue(forge, original);
                typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags).Invoke(_runtime, null);
            }
        }

        // Sample the production camera and its imported sky. This isolates the astronomical background from
        // foreground occluders; the adjacent capture and travel tests keep the normal gameplay culling mask.
        private static Color32[] DrawNightSky(Camera camera, Vector3 direction)
        {
            const int w=128,h=96;
            var target=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
            var texture=new Texture2D(w,h,TextureFormat.RGB24,false);
            var originalTarget=camera.targetTexture;
            var originalActive=RenderTexture.active;
            var originalRotation=camera.transform.rotation;
            float originalAspect=camera.aspect, originalFov=camera.fieldOfView;
            int originalMask=camera.cullingMask;
            var data=camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool post=data!=null && data.renderPostProcessing;
            try
            {
                if (data!=null) data.renderPostProcessing=false;
                camera.cullingMask=0; camera.targetTexture=target; camera.aspect=w/(float)h; camera.fieldOfView=38f;
                camera.transform.rotation=Quaternion.LookRotation(direction,Vector3.forward);
                camera.Render(); RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,w,h),0,0); texture.Apply(false);
                return texture.GetPixels32();
            }
            finally
            {
                if(data!=null) data.renderPostProcessing=post;
                camera.targetTexture=originalTarget; camera.cullingMask=originalMask;
                camera.aspect=originalAspect; camera.fieldOfView=originalFov; camera.transform.rotation=originalRotation;
                RenderTexture.active=originalActive; RenderTexture.ReleaseTemporary(target); Object.Destroy(texture);
            }
        }

        private static float MoonDiscBrightness(Color32[] pixels)
        {
            float signal=0;
            for(int y=44;y<52;y++) for(int x=60;x<68;x++)
            {
                Color32 p=pixels[y*128+x]; signal+=(p.r+p.g+p.b)/(3f*255f);
            }
            return signal/64f;
        }

        [UnityTest]
        public IEnumerator RecordedOrbitRendersALunarDiscStarsAndCloudTransit()
        {
            _runtime.enabled=false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0,24000); TravelStory();
            Assert.That(Game.IsVillage,Is.True);
            var refresh=typeof(ArenaRuntime).GetMethod("RefreshWorldSky",Flags);
            var ticks=typeof(NpcForgeState).GetProperty("ProcessedTicks",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            var forge=Game.Progression.Social.Forge; ulong original=forge.ProcessedTicks;
            refresh.Invoke(_runtime,null);
            var material=RenderSettings.skybox;
            var camera=Camera.main;
            Assert.That(material,Is.Not.Null);
            // A saved reduced-effects preference would switch the clouds off: measure with full effects.
            var air=(AshenAtmosphere)typeof(ArenaRuntime).GetField("_atmosphere",Flags).GetValue(_runtime);
            bool reducedBefore=air.ReducedEffects;
            air.SetPreferences(air.MusicVolume,air.VoiceVolume,air.EffectsVolume,air.Muted,false);
            refresh.Invoke(_runtime,null);
            float clouds=material.GetFloat("_CloudAmount"),stars=material.GetFloat("_StarAmount");
            bool covered=false, clear=false;
            try
            {
                for(ulong sample=0;sample<16;sample++)
                {
                    ticks.SetValue(forge,sample*WorldSkyClock.TicksPerDay/16);
                    refresh.Invoke(_runtime,null);
                    Vector3 moon=material.GetVector("_MoonDirection");
                    if (moon.y < .16f) continue; // the horizon naturally clips a rising/setting disc
                    material.SetFloat("_CloudAmount",0);
                    var disc=DrawNightSky(camera,moon);
                    float unobscured=MoonDiscBrightness(disc);
                    Assert.Greater(unobscured,.36f,"A resolved, luminous full disc must fill the centre of the frame");
                    Assert.Greater(unobscured,disc[8*128+8].g/255f+.18f,"The full moon separates from the sky");
                    material.SetFloat("_CloudAmount",clouds);
                    float seen=MoonDiscBrightness(DrawNightSky(camera,moon));
                    covered |= seen < unobscured*.72f;
                    clear |= seen > unobscured*.90f;
                }
                Assert.IsTrue(covered && clear,"The camera must see both an obscured and an unobscured moon over the persisted orbit");
                material.SetFloat("_CloudAmount",0); material.SetFloat("_StarAmount",1);
                var withStars=DrawNightSky(camera,Vector3.up);
                material.SetFloat("_StarAmount",0);
                var withoutStars=DrawNightSky(camera,Vector3.up);int visibleStars=0;
                for(int i=0;i<withStars.Length;i++) if(withStars[i].b>withoutStars[i].b+7) visibleStars++;
                Assert.Greater(visibleStars,6,"Starlight is present in the actual GPU frame");
            }
            finally
            {
                material.SetFloat("_CloudAmount",clouds); material.SetFloat("_StarAmount",stars);
                air.SetPreferences(air.MusicVolume,air.VoiceVolume,air.EffectsVolume,air.Muted,reducedBefore);
                ticks.SetValue(forge,original); refresh.Invoke(_runtime,null);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator MoonWanesToACrescentAndReturnsFullWithoutSetting()
        {
            _runtime.enabled=false;
            ArrangeCryptKill(); CollectCryptLoot(); MoveStory(0,24000); TravelStory();
            Assert.That(Game.IsVillage,Is.True);
            var refresh=typeof(ArenaRuntime).GetMethod("RefreshWorldSky",Flags);
            var ticks=typeof(NpcForgeState).GetProperty("ProcessedTicks",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            var forge=Game.Progression.Social.Forge; ulong original=forge.ProcessedTicks;
            var light=(Light)typeof(ArenaRuntime).GetField("_sun",Flags).GetValue(_runtime);
            refresh.Invoke(_runtime,null);
            var material=RenderSettings.skybox;
            Assert.That(material,Is.Not.Null);
            float clouds=material.GetFloat("_CloudAmount");
            try
            {
                float thinnest=0f, lowest=1f, dimmest=10f; var shape=new float[64];
                for(ulong sample=0;sample<64;sample++)
                {
                    ticks.SetValue(forge,original+sample*WorldSkyClock.TicksPerLunarCycle/64);
                    ulong hash=Game.ComputeWorldHash(); string save=Game.Progression.SaveString();
                    refresh.Invoke(_runtime,null);
                    Assert.AreEqual(hash,Game.ComputeWorldHash(),"The moon phase cannot write authoritative rules");
                    Assert.AreEqual(save,Game.Progression.SaveString(),"Rendering cannot change a saved checkpoint");
                    float phase=material.GetFloat("_MoonPhase");
                    thinnest=Mathf.Max(thinnest,Mathf.Abs(phase)); shape[sample]=phase;
                    Vector3 moon=material.GetVector("_MoonDirection");
                    lowest=Mathf.Min(lowest,moon.y); dimmest=Mathf.Min(dimmest,light.intensity);
                    Assert.That(material.GetFloat("_Daylight"),Is.EqualTo(0f));
                }
                Assert.Greater(thinnest,2.3f,"The cycle reaches a thin crescent");
                Assert.That(shape[16],Is.GreaterThan(shape[1]),"The moon wanes after the full moon");
                Assert.That(shape[48],Is.LessThan(shape[32]),"Past the crescent the moon waxes back towards full");
                for(int i=1;i<64;i++) Assert.Less(Mathf.Abs(shape[i]-shape[i-1]),.4f,"The shape changes smoothly, without a jump");
                Assert.Greater(lowest,Mathf.Sin(9f*Mathf.Deg2Rad),"The moon never sets");
                Assert.Greater(dimmest,.8f,"The moonlight stays while the shape changes");

                // The real shader draws the shape: a lit full disc, a mostly dark crescent with a bright limb.
                ticks.SetValue(forge,0UL); refresh.Invoke(_runtime,null);
                Assert.That(material.GetFloat("_MoonPhase"),Is.EqualTo(0f).Within(1e-4f),"Every cycle starts at the full moon");
                material.SetFloat("_CloudAmount",0);
                Vector3 up=material.GetVector("_MoonDirection");
                var full=DrawNightSky(Camera.main,up);
                material.SetFloat("_MoonPhase",WorldSkyPresentation_MoonCrescent);
                var crescent=DrawNightSky(Camera.main,up);
                Assert.Greater(MoonDiscBrightness(full),.36f,"The full moon is a bright disc");
                Assert.Less(MoonDiscBrightness(crescent),MoonDiscBrightness(full)*.4f,"The crescent darkens the middle of the disc");
                int brightCrescent=0, brightFull=0;
                foreach(var p in crescent) if(p.r+p.g+p.b>3*110) brightCrescent++;
                foreach(var p in full) if(p.r+p.g+p.b>3*110) brightFull++;
                Assert.Greater(brightCrescent,4,"A bright limb of the crescent stays visible");
                Assert.Less(brightCrescent,brightFull/2,"Most of the disc is in shadow at the crescent");
            }
            finally
            {
                material.SetFloat("_CloudAmount",clouds);
                ticks.SetValue(forge,original); refresh.Invoke(_runtime,null);
            }
            yield return null;
        }

        private const float WorldSkyPresentation_MoonCrescent = ArenaRuntime.MoonCrescentAngle;

        [UnityTest]
        public IEnumerator SkyRebindsAfterSameAreaRebuildAndKeepsInteriorLight()
        {
            _runtime.enabled = false;
            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000); TravelStory();
            Assert.IsTrue(Game.IsVillage);
            var refresh = typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags);
            var rebuild = typeof(ArenaRuntime).GetMethod("BuildWorld", Flags);
            var sunField = typeof(ArenaRuntime).GetField("_sun", Flags);
            refresh.Invoke(_runtime, null);
            var previousSun = (Light)sunField.GetValue(_runtime);
            ulong hash = Game.ComputeWorldHash();
            string save = Game.Progression.SaveString();
            rebuild.Invoke(_runtime, null);
            refresh.Invoke(_runtime, null);
            var replacementSun = (Light)sunField.GetValue(_runtime);
            Assert.AreNotSame(previousSun, replacementSun);
            Assert.AreSame(replacementSun, RenderSettings.sun,
                "Rebuilding at the same saved tick must bind the new directional light");
            Assert.AreEqual(hash, Game.ComputeWorldHash());
            Assert.AreEqual(save, Game.Progression.SaveString());

            // Select an interior only inside this fixture; rendering remains a consumer of Core state.
            typeof(CharacterProgression).GetProperty("EntryAct").SetValue(Game.Progression, 5);
            Assert.AreEqual(5, Game.CurrentAreaId);
            rebuild.Invoke(_runtime, null);
            var roomLight = (Light)sunField.GetValue(_runtime);
            var originalRotation = (Quaternion)typeof(ArenaRuntime).GetField("_worldSkyOriginalSunRotation", Flags).GetValue(_runtime);
            // As if the moon had just turned this light outdoors: the passage must bring back the authored room key.
            roomLight.transform.rotation = Quaternion.LookRotation(new Vector3(.3f, -.4f, .87f), Vector3.up);
            roomLight.color = new Color(.62f, .72f, .96f);
            Color authoredFog = RenderSettings.fogColor;
            Color authoredAmbient = RenderSettings.ambientLight;
            refresh.Invoke(_runtime, null);
            Assert.IsNull(RenderSettings.skybox, "No sky in the storehouse");
            Assert.AreSame(roomLight, RenderSettings.sun, "Rooms keep their authored light (owner 2026-12-05)");
            Assert.IsTrue(roomLight.enabled);
            Assert.Less(Quaternion.Angle(originalRotation, roomLight.transform.rotation), .01f, "No moon key survives passage into the storehouse");
            Assert.Less(Vector4.Distance(roomLight.color, new Color(1f, .91f, .76f)), .001f, "The storehouse keeps its warm authored light");
            Assert.That(roomLight.intensity, Is.EqualTo(1.2f).Within(.001f));
            Assert.AreEqual(authoredFog, RenderSettings.fogColor, "An interior keeps its authored fog");
            Assert.AreEqual(authoredAmbient, RenderSettings.ambientLight, "An interior keeps its authored ambient light");
            Assert.That(RenderSettings.ambientMode, Is.EqualTo(UnityEngine.Rendering.AmbientMode.Flat));
            Assert.AreEqual(CameraClearFlags.SolidColor, Camera.main.clearFlags);
            var heroLight = GameObject.Find(ArenaRuntime.HeroLightName)?.GetComponent<Light>();
            Assert.IsTrue(heroLight == null || !heroLight.enabled, "A place with its own authored light needs no light around the wanderer");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SkyDisposalRestoresLightingOutsideShader()
        {
            _runtime.enabled = false;
            var sun = (Light)typeof(ArenaRuntime).GetField("_sun", Flags).GetValue(_runtime);
            Assert.IsNotNull(sun);
            Color ambientBefore = RenderSettings.ambientLight;
            var ambientProbeBefore = RenderSettings.ambientProbe;
            Color fogBefore = RenderSettings.fogColor;
            float fogDensityBefore = RenderSettings.fogDensity;
            var fogModeBefore = RenderSettings.fogMode;
            var ambientModeBefore = RenderSettings.ambientMode;
            Color sunColorBefore = sun.color;
            float sunIntensityBefore = sun.intensity;

            ArrangeCryptKill();
            CollectCryptLoot();
            MoveStory(0, 24000);
            TravelStory();
            Assert.IsTrue(Game.IsVillage);
            typeof(ArenaRuntime).GetMethod("RefreshWorldSky", Flags).Invoke(_runtime, null);
            Assert.Greater(Vector4.Distance(RenderSettings.ambientLight, ambientBefore), 0.01f,
                "Outdoor rendering must demonstrably override indoor ambient");
            typeof(ArenaRuntime).GetMethod("DisposeWorldSky", Flags).Invoke(_runtime, null);
            Assert.Less(Vector4.Distance(RenderSettings.ambientLight, ambientBefore), .0001f);
            Assert.Less(Vector4.Distance(RenderSettings.fogColor, fogBefore), .0001f);
            Assert.That(RenderSettings.fogDensity, Is.EqualTo(fogDensityBefore).Within(.00001f));
            Assert.AreEqual(fogModeBefore, RenderSettings.fogMode);
            Assert.AreEqual(ambientModeBefore, RenderSettings.ambientMode);
            Assert.AreEqual(ambientProbeBefore, RenderSettings.ambientProbe, "Disposal must restore the ambient probe too");
            Assert.Less(Vector4.Distance(sun.color, sunColorBefore), .0001f);
            Assert.That(sun.intensity, Is.EqualTo(sunIntensityBefore).Within(.0001f));
            yield return null;
        }

    }
}
