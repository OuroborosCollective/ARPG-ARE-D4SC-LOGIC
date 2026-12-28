#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Globalization;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Space = AreArpg.Core.OpenWorldPilotProjection.Space;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class OpenWorldWalkThroughGateTests
    {
        const string EastCliffFixture878 = "Assets/Tests/PlayMode/OpenWorldCliffMovementFixture/";

        static TextAsset EastFixture878(string file)
        {
            string path = EastCliffFixture878 + file + ".txt";
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            Assert.IsNotNull(asset, "Real authored fixture: " + path);
            return asset;
        }

        void EastCliffFrame878()
        {
            var camera = Read<Camera>("_camera");
            Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0, "Blank cliff camera");
            var fade = Read<Image>("_hudFade");
            if (fade.isActiveAndEnabled && fade.canvas != null && fade.canvas.isActiveAndEnabled)
                Assert.LessOrEqual(fade.color.a, .001f, "Cliff overlay obscures the outdoor route");
            Assert.IsTrue(Game.IsVillage && Land != null && !Busy && !Game.GameOver && !Read<bool>("_storageFault"));
            Assert.IsFalse(Game.Progression.PilotUpperCliffVisit.HasValue || Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
            Assert.IsFalse(Game.Progression.Freight.Reported, "Approach must not complete the freight investigation");
        }

        void AssertEastFinger878()
        {
            var capture = Read<ArenaHudTouchCapture>("_resourceTouch");
            Assert.IsTrue(capture.IsCaptured, "The original stick is no longer captured");
            Assert.AreEqual(phone.GetTouch(0).fingerId, capture.FingerId, "A different finger owns the stick");
        }

        long EastCliffDistanceBudget878(ulong beforeSky)
        {
            // Derive elapsed fixed ticks from the real persisted sky clock, not
            // from render frame count (the runtime can catch up several ticks).
            ulong ticks = WorldSkyClock.LunarTicks(Land.SkyTicks + WorldSkyClock.TicksPerLunarCycle - beforeSky);
            Assert.LessOrEqual(ticks, 5UL);
            return (long)ticks * ArenaSimulation.PlayerSpeedMmPerTick;
        }

        IEnumerator WalkEastCliffWaypoints878(Vector2Int[] path)
        {
            Assert.AreEqual(path[0].x, Land.Xmm);
            Assert.AreEqual(path[0].y, Land.Zmm);
            long speed = ArenaSimulation.PlayerSpeedMmPerTick * Game.Progression.MoveSpeedBp / 10000;
            for (int i = 1; i < path.Length - 1; i++)
            {
                int stale = 0;
                long best = long.MaxValue;
                for (int attempt = 0; ; attempt++)
                {
                    long dx = path[i].x - Land.Xmm, dz = path[i].y - Land.Zmm;
                    long d2 = dx * dx + dz * dz;
                    if (d2 <= (speed / 2 + 20) * (speed / 2 + 20)) break;
                    if (d2 < best) { best = d2; stale = 0; }
                    else stale++;
                    Assert.Less(stale, 31, "Actual east waypoint " + i + " blocked at " + Land.Xmm + "," + Land.Zmm);
                    Assert.Less(attempt, 200);
                    var direction = new Vector2(dx, dz).normalized;
                    if (stale > 0)
                    {
                        float angle = (stale % 2 == 0 ? -1 : 1) * ((stale + 1) / 2) * 8f * Mathf.Deg2Rad;
                        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                        direction = new Vector2(direction.x * c - direction.y * s, direction.x * s + direction.y * c);
                    }
                    runtime.ScriptMove((Mathf.RoundToInt(direction.x * 10000), Mathf.RoundToInt(direction.y * 10000)));
                    yield return null;
                    EastCliffFrame878();
                    Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Departure before the physical cliff seam");
                }
            }
            runtime.ScriptMove(null);
            yield return null;
        }

        // Walk from a checked village checkpoint into the actual forest and along
        // the baked cliff line, then reopen the saved last metres. Only the test
        // setup uses Core input. The ledge itself is crossed by one live stick.
        static string PrepareLedge878(ArenaSimulation game, byte[] data, string route, bool outbound, bool accepted)
        {
            void Check(bool ok,string s) { if(!ok) throw new InvalidOperationException(s); }
            void Walk(ArenaSimulation w,long x,long z) { w.SetMoveInput(x,z); w.Step(); Check(!w.GameOver,"game over"); }
            Check(game.IsVillage && game.Progression.Woodland.ReachedAschenzoll, "wrong fixture");
            Check(game.Progression.Freight.Reported == accepted, "freight state before cliff");
            Check(game.Progression.SlateTrail == (accepted ? SlateStage.Accepted : SlateStage.None), "quest history");
            for(int i=0;i<100&&!ResourceLandExpedition.CanDepart(game);i++)
            {
                long dx=ResourceLandExpedition.EntranceXmm-game.PlayerXmm,dz=ResourceLandExpedition.EntranceZmm-game.PlayerZmm;
                Walk(game,Math.Abs(dx)>500?Math.Sign(dx)*10000:0,Math.Abs(dx)<=500?Math.Sign(dz)*10000:0);
            }
            Check(OpenWorldPilotBridge.TryBeginDeparture(game),"village departure");
            for(int i=0;i<410&&game.Progression.OpenWorldPilotTransit.Value.DistanceMm!=game.Progression.OpenWorldPilotTransit.Value.LengthMm;i++)
                Walk(game,10000,0);
            var land=new ResourceLandExpedition(data,true);
            Check(OpenWorldPilotBridge.TryCompleteDeparture(game,land)&&land.AtReturn,"bind");
            var path=Array.ConvertAll(route.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries),
                row => Array.ConvertAll(row.Split('\t'), text => int.Parse(text, CultureInfo.InvariantCulture)));
            Check(path[0][0]==land.Xmm&&path[0][1]==land.Zmm,"initial position");
            long radius=ArenaSimulation.PlayerSpeedMmPerTick*game.Progression.MoveSpeedBp/20000+20;
            bool active=false;
            for(int i=1;i<path.Length&&!active;i++)
            {
                int stale=0;
                long best=long.MaxValue;
                for(int j=0;j<170;j++)
                {
                    long dx=path[i][0]-land.Xmm,dz=path[i][1]-land.Zmm,d2=dx*dx+dz*dz;
                    if(d2<=radius*radius&&i<path.Length-1)break;
                    if(d2<best){best=d2;stale=0;}else stale++;
                    Check(stale<=30&&j<=160,$"waypoint {i} blocked {land.Xmm},{land.Zmm} encounter {land.ActiveEncounterIndex}");
                    float length=MathF.Sqrt(d2);
                    float x=dx/length,z=dz/length;
                    if(stale>0)
                    {
                        float angle=(stale%2==0?-1:1)*((stale+1)/2)*8f*(MathF.PI/180f);
                        float c=MathF.Cos(angle),q=MathF.Sin(angle);
                        (x,z)=(x*c-z*q,x*q+z*c);
                    }
                    long ix=(long)MathF.Round(x*10000),iz=(long)MathF.Round(z*10000),oldX=land.Xmm;
                    bool ordinary=land.ActiveEncounterIndex<0;
                    land.AdvanceSkyTick();
                    land.Step(ix,iz,game.Progression.MoveSpeedBp);
                    if(ordinary && i==path.Length-1 && ix>=200 && land.Xmm>oldX &&
                        land.Xmm<=OpenWorldPilotCliffPath.GateXmm && game.CanBeginPilotCliffVisit)
                    {
                        Check(game.TryBeginPilotCliffVisit(), "real cliff departure");
                        active=true;
                        break;
                    }
                }
            }
            Check(active,"missing cliff departure");
            if (accepted)
            {
                foreach (var stage in new[] { SlateStage.Tracks, SlateStage.Vessel, SlateStage.Letter })
                {
                    for (int i = 0; i < 80 && game.SlateAction != stage; i++)
                    {
                        var dir = game.Progression.PilotCliffVisit.Value.Tangent;
                        Walk(game, dir.X, dir.Z);
                    }
                    Check(game.SlateAction == stage && game.TrySlateAction(stage), "inspect " + stage);
                    Check(!game.TrySlateAction(stage) && game.Progression.SlateTrail == stage, "single receipt " + stage);
                }
            }
            for(int i=0;i<3000;i++)
            {
                var v=game.Progression.PilotCliffVisit.Value;
                if(v.LengthMm-v.DistanceMm<=2200) break;
                var t=v.Tangent;
                Walk(game,t.X,t.Z);
            }
            var near=game.Progression.PilotCliffVisit.Value;
            Check(near.LengthMm-near.DistanceMm<=2200 && !near.AtWaitingPad,"not on lower cliff");
            // Wait using the existing Core's resource sky. Never set or replace the clock.
            for(ulong i=0;i<WorldSkyClock.TicksPerLunarCycle && WorldSkyClock.CurrentLunarTicks(game)!=19199UL;i++)
                Walk(game,0,0);
            Check(WorldSkyClock.CurrentLunarTicks(game)==19199UL,"missing half-moon");
            if(!outbound)
            {
                for(int i=0;i<8&&!game.Progression.PilotCliffVisit.Value.AtWaitingPad;i++) Walk(game,0,-10000);
                Check(game.CanBeginPilotUpperCliffVisit && game.TryBeginPilotUpperCliffVisit(),"legal upper from ledge");
                for(int i=0;i<5;i++) Walk(game,10000,0);
                Check(game.Progression.PilotUpperCliffVisit.Value.DistanceMm>1500,"above ledge");
                for(int i=0;i<600 && WorldSkyClock.CurrentLunarTicks(game)!=19735UL;i++) Walk(game,0,0);
                Check(WorldSkyClock.CurrentLunarTicks(game)==19735UL,"window did not close");
            }
            game.SetMoveInput(0,0);
            return game.SaveHealthCheckpoint();
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchTurnsOntoUpperCliffDuringTheHalfMoon() =>
            HoldAcrossLedge878(true, true);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchCannotSkipTheLetterDuringTheHalfMoon() =>
            HoldAcrossLedge878(true, false);

        [UnityTest, Timeout(420000)]
        public IEnumerator Issue878HeldTouchReturnsDownTheCliffAfterTheLunarGateCloses() =>
            HoldAcrossLedge878(false, true);

        IEnumerator HoldAcrossLedge878(bool outbound, bool accepted)
        {
            Assert.AreEqual(100, ArenaSimulation.TickMs);
            Assert.AreEqual(.1f, Time.captureDeltaTime, .0001f);
            var maps = Read<JourneyMapCatalog>("_journeyMaps");
            var seed = (ulong)typeof(ArenaSimulation).GetField("_runSeed", Hidden).GetValue(Game);
            var catalog = (LootCatalog)typeof(ArenaSimulation).GetField("_lootCatalog", Hidden).GetValue(Game);
            const string reported = "Assets/Tests/PlayMode/OpenWorldImmergruenFixture/actual-unlocked-village.txt";
            var fixture = accepted ? AssetDatabase.LoadAssetAtPath<TextAsset>(reported) : EastFixture878("actual-unlocked-village");
            Assert.IsNotNull(fixture);
            Assert.IsTrue(CharacterProgression.TryLoad(fixture.text, maps, out var saved));
            Assert.AreEqual(accepted, saved.Freight.Reported);
            if (accepted)
            {
                // Same initial quest history as the #877 transport test. Never grant a clue,
                // position, clock, admission or letter. Check the real save reader first.
                saved.SetSection("transport-alchemist-lead.v1", "heard-at-curfew");
                saved.SetSection("transport-alchemist-witness.v1", "escape-accepted");
                saved.SetSection("transport-alchemist-escort.v1", "fissure-entered");
                saved.SetSection("transport-alchemist-guest-right.v1", "crescent");
                saved.SetSection("transport-slate-trail.v1", "accepted");
                string checkpoint = saved.SaveString();
                Assert.IsTrue(CharacterProgression.TryLoad(checkpoint, maps, out saved));
                Assert.AreEqual(checkpoint, saved.SaveString());
                Assert.IsTrue(saved.KnowsAlchemistCrescentMark);
            }
            saved.Social.EnableForge();
            saved.UseCombatV2();
            var source = new ArenaSimulation(saved.HealthCheckpointSeedOr(seed), saved, saved.UnlockedCryptDepth, catalog, maps);
            Assert.IsTrue(source.ResumeHealthCheckpoint());
            string near = PrepareLedge878(source, Resources.Load<TextAsset>("ARE/ResourceLand/Wildwood").bytes,
                EastFixture878("east-route").text, outbound, accepted);
            PlayerPrefs.SetString(Key, near);
            PlayerPrefs.Save();
            yield return Reopen();
            yield return Until(() => !Busy && Land != null, "Reopen the original cliff route", 180);
            Assert.IsTrue(Forest.isLoaded && Game.IsVillage);
            Assert.AreEqual(source.Progression.PilotCliffVisit, Game.Progression.PilotCliffVisit);
            Assert.AreEqual(source.Progression.PilotUpperCliffVisit, Game.Progression.PilotUpperCliffVisit);
            Assert.AreEqual(source.CurrentTick, Game.CurrentTick);
            Assert.AreEqual(source.PlayerHealth, Game.PlayerHealth);
            Assert.AreEqual(accepted ? (outbound ? SlateStage.Letter : SlateStage.Revealed) : SlateStage.None,
                Game.Progression.SlateTrail);
            var camera = Read<Camera>("_camera");
            var previousTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            try
            {
                camera.targetTexture = target;
                CheckHubImage878("before ledge");
                int crossed = 0, after = 0;
                int finger = -1, denied = 0;
                for (int i = 0; i < 32 && after < 4; i++)
                {
                    bool upper = Game.Progression.PilotUpperCliffVisit.HasValue;
                    var lower = Game.Progression.PilotCliffVisit.Value;
                    ulong beforeSky = Land.SkyTicks;
                    ulong lunar = WorldSkyClock.CurrentLunarTicks(Game);
                    if (outbound && !upper && lower.AtWaitingPad)
                    {
                        Assert.IsTrue(OpenWorldPilotGates.BlackCityTimeAllowsTravel(lunar, false), "The lunar window must be open");
                        if (accepted)
                            Assert.IsTrue(Game.CanBeginPilotUpperCliffVisit, "The real opening must be available");
                        else
                        {
                            Assert.IsFalse(Game.CanBeginPilotUpperCliffVisit, "The window alone cannot replace the letter");
                            Assert.IsFalse(Game.TryBeginPilotUpperCliffVisit());
                            denied++;
                        }
                    }
                    if (!outbound)
                        Assert.IsFalse(OpenWorldPilotGates.BlackCityTimeAllowsTravel(lunar, false), "Return outside opening");
                    var before = OpenWorldPilotProjection.Capture(Game);
                    HubTouch878(outbound ? (lower.AtWaitingPad ? Vector2.right : Vector2.down) :
                        (upper ? Vector2.left : Vector2.up));
                    if (i == 0) finger = phone.GetTouch(0).fingerId;
                    Assert.AreEqual(finger, phone.GetTouch(0).fingerId);
                    yield return null;
                    Assert.IsTrue(Forest.isLoaded && Land != null && !Busy && Game.Progression.PilotCliffVisit.HasValue);
                    Assert.IsFalse(Read<bool>("_storageFault") || Game.GameOver);
                    Assert.AreEqual(accepted, Game.Progression.Freight.Reported);
                    Assert.IsFalse(Game.Progression.PilotBlackCityTechnicalVisit.HasValue, "No technical admission");
                    Assert.IsTrue(camera.isActiveAndEnabled && camera.cullingMask != 0);
                    var fade = Read<Image>("_hudFade");
                    if (fade.isActiveAndEnabled && fade.canvas != null && fade.canvas.isActiveAndEnabled)
                        Assert.LessOrEqual(fade.color.a, .001f);
                    var now = OpenWorldPilotProjection.Capture(Game);
                    Assert.IsTrue(before.HasWorldPose && now.HasWorldPose);
                    long dx = now.WorldXmm - before.WorldXmm, dz = now.WorldZmm - before.WorldZmm;
                    long budget = EastCliffDistanceBudget878(beforeSky);
                    Assert.LessOrEqual(dx * dx + dz * dz, budget * budget, "Step budget at cliff turn");
                    bool current = Game.Progression.PilotUpperCliffVisit.HasValue;
                    if (!accepted)
                    {
                        Assert.IsFalse(current);
                        Assert.AreEqual(SlateStage.None, Game.Progression.SlateTrail);
                    }
                    if (upper != current)
                    {
                        crossed++;
                        Assert.AreEqual(outbound, current);
                        TestContext.WriteLine($"ledge outbound={outbound} tick={Game.CurrentTick} sky={lunar} finger={finger} delta={dx},{dz}");
                        CheckHubImage878("at ledge");
                    }
                    else if (crossed == 1 && (dx != 0 || dz != 0)) after++;
                    AssertEastFinger878();
                    Assert.AreEqual(source.CurrentTick, Game.CurrentTick, "Do not advance the parked village");
                }
                if (accepted)
                {
                    Assert.AreEqual(1, crossed);
                    Assert.AreEqual(4, after, "Held touch must advance on the new section");
                    Assert.AreEqual(SlateStage.Revealed, Game.Progression.SlateTrail);
                }
                else
                {
                    Assert.AreEqual(0, crossed);
                    Assert.GreaterOrEqual(denied, 4, "Hold at the closed story gate inside the open lunar window");
                    Assert.IsTrue(Game.Progression.PilotCliffVisit.Value.AtWaitingPad);
                }
                phone.LiftAll();
                phone.Commit();
                yield return null;
                CheckHubImage878("after ledge");
                Assert.IsTrue(CharacterProgression.TryLoad(PlayerPrefs.GetString(Key), maps, out var reread));
                Assert.AreEqual(Game.Progression.PilotCliffVisit, reread.PilotCliffVisit);
                Assert.AreEqual(Game.Progression.PilotUpperCliffVisit, reread.PilotUpperCliffVisit);
                Assert.AreEqual(accepted && outbound, reread.PilotUpperCliffVisit.HasValue);
                Assert.AreEqual(Game.Progression.SlateTrail, reread.SlateTrail);
                Assert.AreEqual(accepted, reread.Freight.Reported);
            }
            finally
            {
                phone.LiftAll();
                if (camera != null) camera.targetTexture = previousTarget;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // Exercise the existing lower approach only. The upper lunar gate and
        // technical-city admission remain separate; this is not a city unlock test.
        [UnityTest, Timeout(1800000)]
        public IEnumerator Issue878HeldStickWalksOntoEastCliffAndReturnsToWildwood()
        {
            PlayerPrefs.SetString(Key, EastFixture878("actual-unlocked-village").text);
            PlayerPrefs.Save();
            yield return Reopen();
            Assert.IsTrue(Game.IsVillage && Game.Progression.Woodland.ReachedAschenzoll);
            Assert.IsFalse(Game.Progression.Freight.Reported);

            var camera = Read<Camera>("_camera");
            var previousTarget = camera.targetTexture;
            var target = RenderTexture.GetTemporary(320, 200, 24);
            try
            {
                camera.targetTexture = target;
                yield return ReachHubForest878();
                var rows = EastFixture878("east-route").text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var path = Array.ConvertAll(rows, row =>
                {
                    var fields = row.Split('\t');
                    return new Vector2Int(int.Parse(fields[0], CultureInfo.InvariantCulture), int.Parse(fields[1], CultureInfo.InvariantCulture));
                });
                var gate = path[path.Length - 1];
                Assert.AreEqual(OpenWorldPilotCliffPath.GateXmm, gate.x);
                Assert.AreEqual(OpenWorldPilotCliffPath.GateZmm, gate.y);
                yield return WalkEastCliffWaypoints878(path);
                Assert.IsFalse(Game.CanBeginPilotCliffVisit, "The tested waypoint must precede the exact anchor");

                // From the last authored waypoint, all movement, including
                // the seam, is a single continuous touch; no extra J or button.
                for (int i = 0; i < 80 && !Game.Progression.PilotCliffVisit.HasValue; i++)
                {
                    var direction = new Vector2(gate.x - Land.Xmm, gate.y - Land.Zmm).normalized;
                    HubTouch878(direction);
                    yield return null;
                    EastCliffFrame878();
                    if (Game.Progression.PilotCliffVisit.HasValue)
                        Assert.IsTrue(OpenWorldPilotCliffPath.ValidAnchor(Land.Xmm, Land.Zmm));
                }
                Assert.IsTrue(Game.Progression.PilotCliffVisit.HasValue, "Walking to the east cliff required an extra action");
                AssertEastFinger878();
                CheckPose(Space.CliffApproach);
                CheckHubImage878("East cliff seam");
                var original = Game.Progression.PilotCliffVisit.Value;
                Assert.LessOrEqual(original.LocalXmm, gate.x, "Automatic join must not point back from an east-side overshoot");
                var parkedTick = Game.CurrentTick;

                for (int i = 0; i < 90 && Game.Progression.PilotCliffVisit.Value.DistanceMm < 12000; i++)
                {
                    var before = Game.Progression.PilotCliffVisit.Value;
                    ulong beforeSky = Land.SkyTicks;
                    HubTouch878(new Vector2(before.Tangent.X, before.Tangent.Z).normalized);
                    yield return null;
                    EastCliffFrame878();
                    AssertEastFinger878();
                    var after = Game.Progression.PilotCliffVisit.Value;
                    Assert.GreaterOrEqual(after.DistanceMm, before.DistanceMm);
                    Assert.LessOrEqual(after.DistanceMm - before.DistanceMm, EastCliffDistanceBudget878(beforeSky));
                    Assert.AreEqual(original.LocalXmm, Land.Xmm);
                    Assert.AreEqual(original.LocalZmm, Land.Zmm);
                    Assert.AreEqual(parkedTick, Game.CurrentTick);
                    CheckPose(Space.CliffApproach);
                }
                Assert.GreaterOrEqual(Game.Progression.PilotCliffVisit.Value.DistanceMm, 12000, "Held stick did not walk the lower approach");
                CheckHubImage878("East cliff real road");

                for (int i = 0; i < 90 && Game.Progression.PilotCliffVisit.HasValue; i++)
                {
                    var before = Game.Progression.PilotCliffVisit.Value;
                    ulong beforeSky = Land.SkyTicks;
                    HubTouch878(new Vector2(-before.Tangent.X, -before.Tangent.Z).normalized);
                    yield return null;
                    EastCliffFrame878();
                    AssertEastFinger878();
                    if (Game.Progression.PilotCliffVisit.HasValue)
                    {
                        var after = Game.Progression.PilotCliffVisit.Value;
                        Assert.LessOrEqual(after.DistanceMm, before.DistanceMm);
                        Assert.LessOrEqual(before.DistanceMm - after.DistanceMm, EastCliffDistanceBudget878(beforeSky));
                        CheckPose(Space.CliffApproach);
                    }
                }
                Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Held stick cannot return from the lower cliff");
                Assert.AreEqual(original.LocalXmm, Land.Xmm);
                Assert.AreEqual(original.LocalZmm, Land.Zmm);
                Assert.AreEqual(parkedTick, Game.CurrentTick);
                AssertEastFinger878();
                CheckPose(Space.WildwoodExterior);
                CheckHubImage878("East cliff returned Wildwood");

                phone.LiftAll();
                for (int i = 0; i < 6; i++)
                {
                    phone.Commit();
                    yield return null;
                    EastCliffFrame878();
                    Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Idle re-entry at the saved seam");
                }
                Assert.IsFalse(Read<ArenaHudTouchCapture>("_resourceTouch").IsCaptured);
                Assert.IsTrue(Game.CanBeginPilotCliffVisit, "Returned anchor remains available for a deliberate departure");
                // A fresh westbound movement at the eligible anchor is walking
                // inside Wildwood, not a second automated cliff entrance.
                long returnedX = Land.Xmm;
                for (int i = 0; i < 10 && Land.Xmm >= returnedX; i++)
                {
                    HubTouch878(Vector2.left);
                    yield return null;
                    EastCliffFrame878();
                    Assert.IsFalse(Game.Progression.PilotCliffVisit.HasValue, "Westbound movement is not east-cliff departure");
                }
                Assert.Less(Land.Xmm, returnedX, "Actually walked west from the eligible anchor");
                Assert.IsTrue(Game.Progression.ResourceLandRoute.HasValue);
                Assert.IsFalse(Game.Progression.PilotUpperCliffVisit.HasValue || Game.Progression.PilotBlackCityTechnicalVisit.HasValue);
            }
            finally
            {
                phone.LiftAll();
                phone.Commit();
                if (camera != null) camera.targetTexture = previousTarget;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
#endif
