#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Globalization;
using Unity.Profiling;
using System.Reflection;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        [UnityTest, Timeout(240000)]
        public IEnumerator Issue878VillageAutosaveBuildsTheLegacyPayloadOnce()
        {
            VillageOnly();
            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= 11500,
                "Move far enough to capture the village pose", 48);
            phone.LiftAll();
            for (int i = 0; i < 3; i++)
            {
                phone.Commit();
                yield return null;
            }
            VillageOnly();
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            var p = Game.Progression;
            Assert.IsNotNull(p.Social.Forge);

            // Exercise the real serializers at this pose. Using the local cost of one payload
            // keeps the limit independent of archive size and Mono object headers.
            T Bind<T>(string name) where T : Delegate =>
                (T)typeof(CharacterProgression).GetMethod(name, Hidden).CreateDelegate(typeof(T), p);
            var sync = Bind<Action>("SyncAllSections");
            var payload = Bind<Func<string>>("WeaponMasteryPayload");
            var sections = Bind<Func<string, string>>("SectionContainer");
            var hash = (Func<string, ulong>)typeof(CharacterProgression)
                .GetMethod("HashText", BindingFlags.NonPublic | BindingFlags.Static)
                .CreateDelegate(typeof(Func<string, ulong>));

            string SinglePass()
            {
                sync();
                string body = payload();
                return sections(body + "|" + hash(body).ToString("X16", CultureInfo.InvariantCulture));
            }

            // Some Unity Mono players expose the byte API but always return zero.
            // Compare real allocation events in that case, using the same unit for
            // all three runs. No frames or other threads enter this sample.
            bool events = GC.GetAllocatedBytesForCurrentThread() == 0;
            long PerSave(Func<string> write)
            {
                const int passes = 16;
                for (int i = 0; i < 4; i++) write();
                if (!events)
                {
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < passes; i++) write();
                    return (GC.GetAllocatedBytesForCurrentThread() - start) / passes;
                }
                using (var recorder = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 1,
                    ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread))
                {
                    Assert.IsTrue(recorder.Valid, "GC.Alloc unavailable");
                    recorder.Start();
                    var control = new byte[4096];
                    recorder.Stop();
                    GC.KeepAlive(control);
                    Assert.IsTrue(recorder.Count > 0 && recorder.GetSample(0).Count > 0, "Invalid allocation control");
                    recorder.Reset();
                    recorder.Start();
                    for (int i = 0; i < passes; i++) write();
                    recorder.Stop();
                    Assert.Greater(recorder.Count, 0);
                    return recorder.GetSample(0).Count / passes;
                }
            }

            string original = p.SaveString();
            var world = Game.ComputeWorldHash();
            var tick = Game.CurrentTick;
            Assert.AreEqual(original, SinglePass());
            Assert.AreEqual(p.StableHash, hash(payload()));
            long once = PerSave(SinglePass), part = PerSave(payload), actual = PerSave(p.SaveString);
            Assert.AreEqual(original, p.SaveString());
            Assert.AreEqual(world, Game.ComputeWorldHash());
            Assert.AreEqual(tick, Game.CurrentTick);
            Assert.IsTrue(CharacterProgression.TryLoad(original, out var saved));
            Assert.AreEqual(original, saved.SaveString());
            string unit = events ? "events" : "bytes";
            Assert.Greater(actual, 0L);
            Assert.Greater(once, 0L);
            TestContext.WriteLine($"WRITER878 unit={unit} tick={tick} chars={original.Length} actual={actual} " +
                $"one={once} extra={actual - once} body={part} world={world}");
            Assert.Greater(part, 0L);
            Assert.LessOrEqual(actual, once + part / 2, "Village save allocates another full payload");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Issue878VillageColdResumeKeepsNeutralDodgeOppositeLastTouchHeading()
        {
            VillageOnly();
            Assert.IsTrue(Game.CombatV2 && !Game.ArrivalScenePending);
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            yield return StickUntil(Vector2.right, () => Game.PlayerXmm >= 11500,
                "Side step along the southern lane", 48);
            Assert.IsTrue(Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
            phone.LiftAll();
            for (int i = 0; i < 3; i++)
            {
                phone.Commit();
                yield return null;
            }

            void Neutral()
            {
                Assert.IsFalse(phone.StickDown || Read<ArenaHudTouchCapture>("_movementTouch").IsCaptured);
                Assert.AreEqual(0, Read<long>("_moveWorldX"));
                Assert.AreEqual(0, Read<long>("_moveWorldZ"));
            }

            IEnumerator Roll(string phase)
            {
                Neutral();
                Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                Assert.GreaterOrEqual(Game.Stamina, Game.DodgeStaminaCost);
                ulong seq = Game.ActionSequence;
                int taps = phone.TapCount;
                bool accepted = false;
                phone.Tap(Layout, Layout.DodgeRect.center);
                for (int i = 0; i < CombatV2Rules.Dodge.Total + 8; i++)
                {
                    phone.Commit();
                    if (i == 0)
                    {
                        Assert.AreEqual(1, phone.TouchCount);
                        var contact = phone.GetTouch(0);
                        Assert.AreEqual(TouchPhase.Began, contact.phase);
                        Assert.IsTrue(Layout.DodgeRect.Contains(Layout.ToGuiTouch(contact.position)));
                    }
                    yield return null;
                    Neutral();
                    if (Game.ActionKind == CombatActionKind.Dodge) accepted = true;
                    if (accepted && Game.ActionKind == CombatActionKind.None && !phone.Busy) break;
                }
                Assert.IsTrue(accepted, phase + " neutral tap must start a dodge");
                Assert.AreEqual(taps + 1, phone.TapCount);
                Assert.AreEqual(seq + 1, Game.ActionSequence);
                Assert.AreEqual(CombatActionKind.None, Game.ActionKind);
                VillageOnly();
            }

            Neutral();
            long x = Game.PlayerXmm, z = Game.PlayerZmm;
            Assert.AreEqual(x, Game.PrevPlayerXmm);
            Assert.AreEqual(z, Game.PrevPlayerZmm);
            long fx = Game.FacingXbp, fz = Game.FacingZbp;
            Assert.Greater(fx, System.Math.Abs(fz), "The last step must face east");
            Assert.IsTrue(Game.CanStand(x, z));
            CheckPose(OpenWorldPilotProjection.Space.Village);
            runtime.SendMessage("OnApplicationPause", true);
            Assert.IsFalse(Read<bool>("_storageFault"));
            string primary = PlayerPrefs.GetString(Key);
            Assert.IsTrue(CharacterProgression.TryLoad(primary, Read<JourneyMapCatalog>("_journeyMaps"), out var saved));
            Assert.AreEqual(2, saved.EntryAct);

            // Exercise the warm and cold paths from the very same pause save.
            // Neither roll writes to the slot or restores a pose via test code.
            runtime.SendMessage("OnApplicationPause", false);
            yield return Roll("warm");
            long liveX = Game.PlayerXmm - x, liveZ = Game.PlayerZmm - z;
            Assert.Less(liveX * fx + liveZ * fz, 0L, "Neutral rolls backwards on an open lane");
            Assert.IsTrue(primary == PlayerPrefs.GetString(Key), "Warm control replaced the pause save");

            yield return Reopen();
            VillageOnly();
            Assert.AreEqual(x, Game.PlayerXmm, "Cold contact X");
            Assert.AreEqual(z, Game.PlayerZmm, "Cold contact Z");
            Assert.IsTrue(Game.CanStand(x, z));
            long coldFx = Game.FacingXbp, coldFz = Game.FacingZbp;
            yield return Roll("cold");
            long coldX = Game.PlayerXmm - x, coldZ = Game.PlayerZmm - z;
            TestContext.WriteLine($"Village ({x},{z}) live heading=({fx},{fz}) roll=({liveX},{liveZ}) " +
                $"cold heading=({coldFx},{coldFz}) roll=({coldX},{coldZ})");
            CollectionAssert.AreEqual(new[] { liveX, liveZ, fx, fz }, new[] { coldX, coldZ, coldFx, coldFz },
                "The first neutral roll after a cold read must match the warm displacement and heading");
        }
    }
}
#endif
