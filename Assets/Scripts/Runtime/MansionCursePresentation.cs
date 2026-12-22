using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private static readonly string[] GuestNames = { "Elin", "Mara", "Torge", "Neris", "Jorun" };
        private static readonly string[] GuestKeepsakes = { "Silberkamm", "Siegelring", "Brief", "Kettenglied", "Schlüssel" };
        private readonly GameObject[] _mansionItems = new GameObject[5], _mansionGuests = new GameObject[5];
        private readonly GameObject[] _mansionCaptives = new GameObject[5];
        private GameObject _mansionBone, _mansionReleasedScribe;

        private string MansionCurseAction()
        {
            if (_resourceLand == null) return null;
            if (CanInspectMansionGuestBook) return UiText.T("Schale mit Gästebuch vergleichen");
            int id = _resourceLand.FindMansionItem();
            if (id >= 0) return UiText.T("Aufheben:") + " " + UiText.T(GuestKeepsakes[id]);
            if (_resourceLand.CanTakeMansionBone) return UiText.T("Fingerknochen aufnehmen");
            if (_mansionGuestBook == null) return null;
            if (_resourceLand.CanReadMansionBone) return UiText.T("Mit dem Fingerknochen ins Gästebuch schreiben");
            id = _resourceLand.NextMansionReturn;
            return id < 0 ? null : UiText.T("Zurückgeben:") + " " + UiText.T(GuestKeepsakes[id]) + " (" + GuestNames[id] + ")";
        }

        private bool UseMansionCurseAction()
        {
            if (_resourceLand == null) return false;
            if (CanInspectMansionGuestBook) return _resourceLand.TryInspectMansionGuestBook();
            int id = _resourceLand.FindMansionItem();
            if (id >= 0) return _resourceLand.TryTakeMansionItem(id);
            if (_resourceLand.CanTakeMansionBone) return _resourceLand.TryTakeMansionBone();
            if (_mansionGuestBook == null) return false;
            if (_resourceLand.CanReadMansionBone) return _resourceLand.TryReadMansionBone();
            return _resourceLand.TryReturnMansionItem(_resourceLand.NextMansionReturn);
        }

        private GUIStyle _mansionBookStyle;
        private static Rect MansionBookRect(ArenaHudLayout layout)
        {
            var action = layout.ContextActionRect;
            return new Rect(action.center.x - 206f, action.y - 100f, 412f, 94f);
        }

        private string MansionBookText()
        {
            if (_resourceLand.MansionRewardEarned)
                return UiText.T("Gästebuch\nAlle Namen sind frei. In der Falz lag ein Stück Runenerz.");
            if (_resourceLand.MansionCurseLifted)
                return UiText.T("Gästebuch\nDie Tinte ist trocken. Wer noch fehlt, wartet auf seinen Gegenstand.");
            return UiText.T("Gästebuch\nUnter dem Strich steht Elin wie auf der Schale.\nBring den Gästen zurück, was sie verloren. Nur die Feder aus Knochen beendet den Fluch.");
        }

        private Vector3 MansionRenderPoint(long x, long z)
        {
            var point = ResourceLandOffset + new Vector3(x * .001f, _resourceLand.MansionGroundHeight(x, z) * .001f, z * .001f);
            point.y = VisibleMansionFloor(point.x, point.z, point.y);
            return point;
        }

        private GameObject MansionQuestShape(string name, PrimitiveType primitive, Vector3 pos, Vector3 scale, Color color, Transform parent)
        {
            var view = Shape(primitive, name, pos, scale, color);
            var col = view.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            view.SetParent(parent, true);
            return view.gameObject;
        }

        private void RefreshMansionCurseViews()
        {
            if (_wildwoodActorRoot == null || _resourceLand == null) return;
            var land = _resourceLand;
            uint t = (uint)(land.SkyTicks % 64);
            for (int id = 0; id < _mansionItems.Length; id++)
            {
                var point = ResourceLandExpedition.MansionItemPosition(id);
                bool present = land.InMansion && land.MansionItemAvailable(id);
                if (present && _mansionItems[id] == null)
                    _mansionItems[id] = MansionQuestShape("Fundstück · " + GuestKeepsakes[id], PrimitiveType.Cube,
                        MansionRenderPoint(point.X, point.Z) + Vector3.up * .12f, new Vector3(.20f, .08f, .15f),
                        new Color(.80f, .61f, .30f), _wildwoodActorRoot);
                if (_mansionItems[id] != null && _mansionItems[id].activeSelf != present) _mansionItems[id].SetActive(present);
                bool free = land.InMansion && land.MansionGuestFreed(id);
                bool captive = land.InMansion && id < land.MansionGuestCount && !free;
                if (captive && _mansionCaptives[id] == null)
                    _mansionCaptives[id] = MansionQuestShape("Gefangen · " + GuestNames[id], PrimitiveType.Capsule,
                        MansionRenderPoint(point.X, point.Z) + Vector3.up * .83f, new Vector3(.34f, .83f, .34f),
                        new Color(.18f, .31f, .40f), _wildwoodActorRoot);
                if (_mansionCaptives[id] != null && _mansionCaptives[id].activeSelf != captive)
                    _mansionCaptives[id].SetActive(captive);
                if (free && _mansionGuests[id] == null)
                {
                    var ground = MansionRenderPoint(point.X, point.Z);
                    var guest = new GameObject("Befreit · " + GuestNames[id]).transform;
                    guest.SetParent(_wildwoodActorRoot, true); guest.position = ground + Vector3.up * .85f;
                    if (!PassiveArtVisuals.TryBindGrounded(guest, "Villager" + (id % 3), ground.y))
                        MansionQuestShape("Gast · " + GuestNames[id], PrimitiveType.Capsule, guest.position,
                            new Vector3(.45f, .85f, .45f), new Color(.34f, .52f, .57f), guest);
                    _mansionGuests[id] = guest.gameObject;
                }
                if (_mansionGuests[id] == null) continue;
                if (_mansionGuests[id].activeSelf != free) _mansionGuests[id].SetActive(free);
                if (!free) continue;
                // A short, fixed walk loops without accumulating motion or crossing a wall between its endpoints.
                int phase = ((int)t + id * 11) % 64;
                long dx = (phase < 32 ? phase : 64 - phase) * 24L - 384L;
                long x = point.X + dx;
                _mansionGuests[id].transform.position = MansionRenderPoint(land.MansionCanWalk(point.X, point.Z, x) ? x : point.X, point.Z) + Vector3.up * .85f;
                _mansionGuests[id].transform.rotation = Quaternion.Euler(0, phase < 32 ? 90 : -90, 0);
            }
            var boss = ResourceLandExpedition.NightScribe;
            bool bone = land.InMansion && land.MansionBoneOnGround;
            if (bone && _mansionBone == null)
                _mansionBone = MansionQuestShape("Fingerknochen des Nachtschreibers", PrimitiveType.Capsule,
                    MansionRenderPoint(boss.HomeX, boss.HomeZ) + Vector3.up * .10f, new Vector3(.08f, .20f, .08f),
                    new Color(.78f, .75f, .65f), _wildwoodActorRoot);
            if (_mansionBone != null && _mansionBone.activeSelf != bone) _mansionBone.SetActive(bone);
            bool released = land.InMansion && land.MansionCurseLifted;
            if (released && _mansionReleasedScribe == null)
            {
                var pos = MansionRenderPoint(boss.HomeX, boss.HomeZ);
                var view = new GameObject("Nachtschreiber · befreit").transform;
                view.SetParent(_wildwoodActorRoot, true); view.position = pos + Vector3.up * .90f;
                if (!PassiveArtVisuals.TryBindGrounded(view, boss.Art, pos.y))
                    MansionQuestShape("Nachtschreiber · Gestalt", PrimitiveType.Capsule, view.position,
                        new Vector3(.42f, .90f, .42f), new Color(.46f, .58f, .74f), view);
                _mansionReleasedScribe = view.gameObject;
            }
            if (_mansionReleasedScribe != null && _mansionReleasedScribe.activeSelf != released) _mansionReleasedScribe.SetActive(released);
        }

        private void ClearMansionCurseViews()
        {
            System.Array.Clear(_mansionItems, 0, _mansionItems.Length);
            System.Array.Clear(_mansionGuests, 0, _mansionGuests.Length);
            System.Array.Clear(_mansionCaptives, 0, _mansionCaptives.Length);
            _mansionBone = _mansionReleasedScribe = null;
        }
    }
}
