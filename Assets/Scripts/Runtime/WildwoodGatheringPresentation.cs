using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// #277 step 3: the Wildwood's nine gathering spots (Core plans them from the ground: trees lowest, Hartfell bushes
    /// highest, adits between). A spot shows a simple stand-in (trunk, ore heap, bush) built from primitives, so the
    /// feature needs no private art; the Core decides reach, yields and uses. E or the on-screen button gathers, three
    /// times per spot, and the spots come back at a rest point.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private const int GatherSpotSlots = ResourceLandExpedition.GatherSpotsPerKind * 3;
        private readonly GameObject[] _gatherViews = new GameObject[GatherSpotSlots];
        private bool _gatherRequested;
        private System.Func<string> _wildwoodGatherResult;
        private float _wildwoodGatherResultUntil;

        private int GatherSpotAtHand => _resourceLand != null && !_resourceBusy && !_storageFault ? _resourceLand.NearGatherSpot : -1;

        // The gather button takes the context slot only when no mansion talk or curse action outranks it.
        private bool ResourceLandShowsGatherHud => GatherSpotAtHand >= 0 && !CanTalkToMansionTraveler &&
            !CanPickUpMansionBowl && MansionCurseAction() is null;

        private bool QueueWildwoodGather()
        {
            if (_resourceBusy || _resourceRequested || _storageFault || _gatherRequested || _mansionRequest.HasValue ||
                _mansionCandleRequested || _mansionTravelerRequested || _mansionGuestBookRequested || GatherSpotAtHand < 0) return false;
            _gatherRequested = true;
            return true;
        }

        private Vector3 GatherRenderPoint(int index)
        {
            long x = _resourceLand.GatherSpotX(index), z = _resourceLand.GatherSpotZ(index);
            return ResourceLandOffset + new Vector3(x * .001f, _resourceLand.GatherSpotHeight(index) * .001f, z * .001f);
        }

        private void RefreshGatherViews()
        {
            if (_wildwoodActorRoot == null || _resourceLand == null) return;
            for (int i = 0; i < GatherSpotSlots; i++)
            {
                bool planned = i < _resourceLand.GatherSpotCount;
                bool present = planned && !_resourceLand.InMansion && _resourceLand.GatherSpotAvailable(i);
                if (planned && !_resourceLand.InMansion && _gatherViews[i] == null)
                {
                    var kind = _resourceLand.GatherSpotKind(i);
                    var foot = GatherRenderPoint(i);
                    string name = UiText.T(ResourceLandExpedition.GatherLabel(kind));
                    _gatherViews[i] = new GameObject("Sammelstelle · " + name).transform.gameObject;
                    _gatherViews[i].transform.SetParent(_wildwoodActorRoot, true);
                    switch (kind)
                    {
                        case WildwoodGatherKind.Wood:
                            MansionQuestShape("Stamm", PrimitiveType.Cylinder, foot + Vector3.up * .8f, new Vector3(.42f, .8f, .42f),
                                new Color(.36f, .26f, .17f), _gatherViews[i].transform);
                            MansionQuestShape("Krone", PrimitiveType.Sphere, foot + Vector3.up * 2.1f, new Vector3(1.6f, 1.3f, 1.6f),
                                new Color(.22f, .34f, .20f), _gatherViews[i].transform);
                            break;
                        case WildwoodGatherKind.Ore:
                            MansionQuestShape("Erzhaufen", PrimitiveType.Cube, foot + Vector3.up * .35f, new Vector3(1.1f, .7f, .9f),
                                new Color(.30f, .31f, .33f), _gatherViews[i].transform);
                            MansionQuestShape("Glutader", PrimitiveType.Cube, foot + Vector3.up * .72f, new Vector3(.32f, .10f, .26f),
                                new Color(.78f, .42f, .16f), _gatherViews[i].transform);
                            break;
                        default:
                            for (int b = 0; b < 3; b++)
                                MansionQuestShape("Hartfellstrauch " + (b + 1), PrimitiveType.Sphere,
                                    foot + new Vector3((b - 1) * .42f, .45f, (b % 2) * .3f), new Vector3(.75f, .6f, .75f),
                                    new Color(.47f, .43f, .30f), _gatherViews[i].transform);
                            break;
                    }
                }
                if (_gatherViews[i] != null && _gatherViews[i].activeSelf != present) _gatherViews[i].SetActive(present);
            }
        }

        private void ClearGatherViews()
        {
            // The views hang under the Wildwood actor root, which is destroyed with the outing; only forget them here.
            for (int i = 0; i < _gatherViews.Length; i++) _gatherViews[i] = null;
            _gatherRequested = false;
            _wildwoodGatherResult = null;
        }

        private static string GatherYieldText(int[] yields)
        {
            string text = "";
            for (int i = 0; i < yields.Length; i++)
            {
                if (yields[i] <= 0) continue;
                string name = UiText.T(HealingFlask.MaterialName((MaterialKind)i));
                text += (text.Length > 0 ? ", " : "") + name + " +" + yields[i];
            }
            return text.Length > 0 ? text : UiText.T("nichts gefunden");
        }

        private void ProcessWildwoodGather()
        {
            int index = GatherSpotAtHand;
            if (index < 0 || !_resourceLand.TryGatherSpot(index, out int[] yields))
            {
                SetWildwoodGatherResult(() => UiText.T("Hier ist nichts mehr zu holen."));
                return;
            }
            string label = ResourceLandExpedition.GatherLabel(_resourceLand.GatherSpotKind(index));
            int left = ResourceLandExpedition.GatherActionsPerSpot - _resourceLand.GatherSpotUses(index);
            // The caller (StepResourceLand) saves the step because it changed the spot.
            SetWildwoodGatherResult(() => UiText.T(label) + ": " + GatherYieldText(yields) +
                (left > 0 ? "" : " – " + UiText.T(ResourceLandExpedition.GatherSpentLabel)));
        }

        private void SetWildwoodGatherResult(System.Func<string> result)
        {
            SetMessage(result);
            _wildwoodGatherResult = result;
            _wildwoodGatherResultUntil = Time.unscaledTime + 4f;
        }

        private void DrawWildwoodGatherResult(ArenaHudLayout layout)
        {
            if (_wildwoodGatherResult == null || Time.unscaledTime >= _wildwoodGatherResultUntil || _resourceLand.InMansion) return;
            var action = layout.ContextActionRect;
            GUI.Box(new Rect(action.x, action.y - 82f, action.width, 76f), _wildwoodGatherResult());
        }

        private void DrawWildwoodGatherHud(ArenaHudLayout layout)
        {
            int index = GatherSpotAtHand;
            if (index < 0) return;
            var kind = _resourceLand.GatherSpotKind(index);
            int left = ResourceLandExpedition.GatherActionsPerSpot - _resourceLand.GatherSpotUses(index);
            if (left <= 0)
            {
                GUI.Box(layout.ContextActionRect, UiText.T(ResourceLandExpedition.GatherLabel(kind)) + "\n" +
                    UiText.T(ResourceLandExpedition.GatherSpentLabel));
                return;
            }
            if (GUI.Button(layout.ContextActionRect, UiText.T(ResourceLandExpedition.GatherLabel(kind)) + " (" +
                UiText.T("übrig:") + " " + left + ")")) QueueWildwoodGather();
        }
    }
}
