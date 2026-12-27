using AreArpg.Core;
using UnityEngine;
using UnityEngine.UI;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private RectTransform _slateRadar, _slateDot;
        private Text _slateDistance;
        private string _slateNotice;
        private SlateStage _slateQueued;

        private static string SlateLabel(SlateStage action)
        {
            bool en = UiText.English;
            switch (action)
            {
                case SlateStage.Lesson: return en ? "Brew with the alchemist" : "Gemeinsam brauen";
                case SlateStage.Accepted: return en ? "Accept the investigation" : "Spurensuche annehmen";
                case SlateStage.Tracks: return en ? "Inspect the wheel tracks" : "Fahrspuren untersuchen";
                case SlateStage.Vessel: return en ? "Turn the vessel over" : "Gefäß umdrehen";
                case SlateStage.Letter: return en ? "Read the letter" : "Brief lesen";
                case SlateStage.Guard: return en ? "Describe the marked vessels" : "Gefäße mit Halbmond beschreiben";
                case SlateStage.Reception: return en ? "Check the entrance" : "Eingang prüfen";
                default: return null;
            }
        }

        private static string SlateFinding(SlateStage step)
        {
            bool en = UiText.English;
            switch (step)
            {
                case SlateStage.Lesson: return en ? "You brewed a ward potion together." : "Ihr habt gemeinsam einen Schutztrank gebraut.";
                case SlateStage.Accepted: return en ? "Search the empty transfer site on the eastern cliff path." : "Suche den verlassenen Umschlagplatz am östlichen Klippenweg.";
                case SlateStage.Tracks: return en ? "Fresh cart tracks lead east past abandoned vessels." : "Frische Karrenspuren führen an zurückgelassenen Gefäßen vorbei nach Osten.";
                case SlateStage.Vessel: return en ? "A tiny crescent carved into the base, just as the alchemist described." : "Ein kleiner eingeritzter Halbmond am Boden, wie vom Alchemisten beschrieben.";
                case SlateStage.Letter: return en ? "“We reached the highest cliffs by day. I may quit. What if the sedative wears off while we wait?”" :
                    "„Bei Tag an den höchsten Klippen. Ich will vielleicht aussteigen. Hält die Betäubung, solange wir warten?“";
                case SlateStage.Revealed: return en ? "The mist lifts. A path leads to a city of black slate." : "Der Nebel weicht. Hinter dem Klippenweg erscheint eine Stadt aus schwarzem Schiefer.";
                case SlateStage.Guard: return en ? "“Deliveries? Ask at the receiving house behind the gate.”" : "„Lieferungen? Frag im Annahmehaus hinter dem Tor.“";
                case SlateStage.Reception: return en ? "You have reached the receiving house." : "Du hast das Annahmehaus erreicht.";
                default: return "";
            }
        }

        private void WaitForSlateWindow()
        {
            if (_storageFault || SimulationPaused || !_game.TryWaitForSlateWindow()) return;
            _pilotCliffAccumulator = 0;
            _pilotCliffMoved = false;
            _slateNotice = UiText.English ? "A half moon shines in the night sky." : "Der Halbmond steht am Nachthimmel.";
            SaveCharacter();
            RefreshWorldSky();
            RefreshResourceHud(CurrentHudLayout());
        }

        private void PerformSlateAction(SlateStage action)
        {
            if (_storageFault || SimulationPaused || action == SlateStage.None || _game.SlateAction != action) return;
            if (!_game.TrySlateAction(action))
            {
                SetMessage(() => UiText.English ? "Make room in your pack." : "Schaffe Platz im Gepäck.");
                return;
            }
            SetMessage(() => SlateFinding(action));
            _slateNotice = SlateFinding(action);
            SaveCharacter();
        }

        private string SlateObjective()
        {
            var stage = _game.Progression.SlateTrail;
            bool en = UiText.English;
            if (PilotHiddenFjordActive)
            {
                if (stage == SlateStage.None) return en ? "Brew a ward potion together at the lodging." : "Braut gemeinsam einen Schutztrank in der Unterkunft.";
                if (stage == SlateStage.Lesson) return en ? "The alchemist offers an investigation." : "Der Alchemist bietet eine Spurensuche an.";
                if (stage < SlateStage.Reception) return en ? "Return through the fissure to the resource lands." : "Kehre durch die Felsspalte ins Ressourcenland zurück.";
                return SlateFinding(stage);
            }
            if (stage < SlateStage.Accepted) return null;
            if (!PilotCliffActive)
            {
                if (stage == SlateStage.Reception) return null;
                return en ? "Take the eastern cliff path." : "Folge dem östlichen Klippenweg.";
            }
            switch (stage)
            {
                case SlateStage.Accepted: return en ? "Inspect the fresh tracks at the transfer site." : "Untersuche die frischen Fahrspuren am Umschlagplatz.";
                case SlateStage.Tracks: return en ? "Examine the base of a vessel." : "Prüfe den Boden eines Liefergefäßes.";
                case SlateStage.Vessel: return en ? "Read the letter by the tracks." : "Lies den Brief bei den Spuren.";
                case SlateStage.Letter: return en ? "Follow the tracks to the highest cliffs." : "Folge den Spuren zu den höchsten Klippen.";
                case SlateStage.Revealed:
                    if (_game.SlateAction == SlateStage.Guard) return en ? "Guard · “What brings you here?”" : "Torwächter · „Was führt dich hierher?“";
                    return en ? "Go to the city gate." : "Gehe zum Stadttor.";
                case SlateStage.Guard: return en ? "Find the receiving house behind the gate." : "Finde das Annahmehaus hinter dem Tor.";
                default: return null;
            }
        }

        private bool SlateBearing(out Vector2 delta)
        {
            delta = default;
            var p = _game.Progression;
            var pose = OpenWorldPilotProjection.Capture(_game);
            if (!pose.HasWorldPose || p.SlateTrail == SlateStage.Reception) return false;
            if (_game.TrySlateTarget(out long x, out long z))
            {
                // Reach the street corner before turning south toward the entrance.
                if (p.SlateTrail == SlateStage.Guard && pose.WorldXmm < x - 850 && pose.WorldZmm >= ArenaSimulation.SlateGuardZ - 850)
                    z = ArenaSimulation.SlateGuardZ;
            }
            else if (p.SlateTrail < SlateStage.Accepted) return false;
            else if (pose.Location == OpenWorldPilotProjection.Space.HiddenFjordTechnical)
            {
                var visit = p.PilotHiddenFjordVisit.Value;
                x = visit.AnchorXmm;
                z = visit.AnchorZmm;
            }
            else if (pose.Location == OpenWorldPilotProjection.Space.WildwoodExterior)
            {
                x = OpenWorldPilotCliffPath.GateXmm + OpenWorldPilotProjection.WildwoodOffsetXmm;
                z = OpenWorldPilotCliffPath.GateZmm + OpenWorldPilotProjection.WildwoodOffsetZmm;
            }
            else if (pose.Location == OpenWorldPilotProjection.Space.UpperCliffApproach)
            {
                var point = OpenWorldPilotUpperCliffPath.Pose(p.PilotUpperCliffVisit.Value.DistanceMm + 10000, 0);
                x = point.X; z = point.Z;
            }
            else if (pose.Location == OpenWorldPilotProjection.Space.CliffApproach)
            {
                var v = p.PilotCliffVisit.Value;
                var point = OpenWorldPilotCliffPath.Pose(v.DistanceMm - v.JoinLengthMm + 10000, 0);
                x = point.X; z = point.Z;
            }
            else return false;
            delta = new Vector2(x - pose.WorldXmm, z - pose.WorldZmm) * .001f;
            return true;
        }

        private void BuildSlateRadar(ArenaHudLayout layout)
        {
            _slateRadar = AshenUiTheme.Image("TrailCompass", _resourceHudRoot, AshenUiTheme.Ring, Color.white).rectTransform;
            AshenUiTheme.Place(_slateRadar, layout.MinimapRect);
            RectTransform Dot(string name, float size, Color tint)
            {
                var dot = AshenUiTheme.Image(name, _slateRadar, AshenUiTheme.Glow, tint, false).rectTransform;
                dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(.5f,.5f);
                dot.sizeDelta = new Vector2(size,size);
                dot.anchoredPosition = Vector2.zero;
                return dot;
            }
            Dot("Hero", 20, Color.white);
            _slateDot = Dot("Objective", 29, new Color(.32f,1f,.52f));
            _slateDistance = ResourceHudLabel("Distance", _slateRadar, new Rect(10,106,144,26), 14, TextAnchor.MiddleCenter);
        }

        private void UpdateSlateRadar()
        {
            Vector2 delta = default;
            bool visible = OpenWorldPilotRuntimeEnabled && !_resourceLand.InMansion && SlateBearing(out delta);
            _slateRadar.gameObject.SetActive(visible);
            if (!visible) return;
            float yaw = _cameraRig != null ? _cameraRig.ViewYaw : 0f;
            _slateDot.anchoredPosition = Quaternion.Euler(0,0,yaw) * Vector2.ClampMagnitude(delta * 3.6f, 66f);
            _slateDistance.text = Mathf.CeilToInt(delta.magnitude) + " m";
        }
    }
}
