using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;
using UnityEngine.UI;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Modal character / inventory / quest / options menu (uGUI with real raycasts). While open the
    /// simulation is paused and gameplay input is ignored; every displayed value is read from the Core.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        public const int MenuCharacter = 0, MenuInventory = 1, MenuQuests = 2, MenuSettings = 3, MenuCompanion = 4, MenuSkills = 5, MenuStats = 6;
        public static readonly string[] MenuTitles = { "CHARAKTER", "TASCHE", "QUESTS", "OPTIONEN", "BEGLEITER", "FÄHIGKEITEN", "WERTE" };
        public static readonly string[] ArmorSlots = { "KOPF", "BRUST", "HÄNDE", "BEINE" };
        public static readonly string[] TrinketSlots = { "WAFFE", "NEBENHAND", "AMULETT", "RING" };
        private static readonly KeyCode[] MenuShortcuts = { KeyCode.K, KeyCode.I, KeyCode.L, KeyCode.F8, KeyCode.O, KeyCode.P, KeyCode.U };

        private int _menuTab = -1;
        private Canvas _menuCanvas;
        private RectTransform _menuRoot;
        private int _selectedItem;
        private int _inventoryPage;
        private const int InventoryColumns = 6, InventoryRows = 5;
        private const int InventoryPageSize = InventoryColumns * InventoryRows;
        private Vector2 _menuScreenSize;
        private Rect _menuSafeArea;
        private bool _menuCredits, _menuGraphics;
        private Camera _portraitCamera;
        private RenderTexture _portraitTexture;
        private const int PortraitLayer = 30;
        private readonly Dictionary<Transform, int> _portraitOriginalLayers = new Dictionary<Transform, int>();

        public bool MenuOpen { get { return _menuTab >= 0; } }
        public int MenuTab { get { return _menuTab; } }

        /// <summary>Open (or switch to) a menu tab; releases held gameplay input first.</summary>
        public void OpenMenu(int tab)
        {
            ExitFilms();
            _menuTab = Mathf.Clamp(tab, 0, MenuTitles.Length - 1);
            _menuGraphics = false;
            _hungerJournalOpen = false;
            if (_game != null) _game.SetMoveInput(0, 0);
            ReleasePresentationTouches();
            BuildMenu();
        }

        public void CloseMenu()
        {
            ExitFilms();
            _menuTab = -1; _menuCredits = false; _menuGraphics = false;
            if (_menuRoot != null) Destroy(_menuRoot.gameObject);
            _menuRoot = null;
            RestorePortraitLayers();
        }

        /// <summary>Menu hotkeys and Escape; returns true while the modal menu owns input.</summary>
        private bool PollMenuInput()
        {
            if (_filmView != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) LeaveFilmLayer();
                return true;
            }
            foreach(var key in MenuShortcuts)if(Input.GetKeyDown(key))return TryMenuShortcut(key);
            if (!MenuOpen) return false;
            if (Input.GetKeyDown(KeyCode.Escape) && !LeaveFilmLayer()) CloseMenu();
            if (_game != null) _game.SetMoveInput(0, 0);
            ReleasePresentationTouches();
            return true;
        }
        private bool TryMenuShortcut(KeyCode key)
        {
            int tab=System.Array.IndexOf(MenuShortcuts,key);
            if(tab<0)return false;
            if(_menuTab==tab)CloseMenu();else OpenMenu(tab);
            return true;
        }

        private void EnsureMenuCanvas(ArenaHudLayout l)
        {
            if (_menuCanvas == null)
            {
                var go = new GameObject("ARE_Menu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                go.transform.SetParent(transform, false); go.layer = 5;
                _menuCanvas = go.GetComponent<Canvas>();
                _menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay; _menuCanvas.sortingOrder = 20;
                go.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            }
            // Measure text at the new density immediately, including the first frame after a resize.
            _menuCanvas.scaleFactor = l.Scale;
            _menuCanvas.GetComponent<CanvasScaler>().scaleFactor = l.Scale;
        }

        private void BuildMenu()
        {
            if (_filmView != null) { _filmView.Close(); _filmView = null; }
            RestorePortraitLayers();
            EnsureEventSystem();
            ArenaHudLayout l = CurrentHudLayout();
            EnsureMenuCanvas(l);
            _menuScreenSize = new Vector2(HudScreenWidth, HudScreenHeight);
            _menuSafeArea = l.SafeArea;
            if (_menuRoot != null) Destroy(_menuRoot.gameObject);
            _menuRoot = AshenUiTheme.Node("SafeRoot", _menuCanvas.transform);
            float screenH = Mathf.Max(HudScreenHeight, 1f);
            _menuRoot.anchoredPosition = new Vector2(l.SafeArea.xMin / l.Scale, -(screenH - l.SafeArea.yMax) / l.Scale);
            _menuRoot.sizeDelta = new Vector2(l.Width, l.Height);

            var shade = AshenUiTheme.Image("Shade", _menuRoot, null, new Color(0.02f, 0.015f, 0.01f, 0.78f), false);
            AshenUiTheme.Stretch(shade.rectTransform, -4000f); shade.raycastTarget = true;

            Rect win = new Rect(Mathf.Round(l.Width * 0.04f), 14f, Mathf.Round(l.Width * 0.92f), l.Height - 28f);
            var window = AshenUiTheme.Frame("Window", _menuRoot, win);
            Transform w = window.transform;
            _filmBackground = window.gameObject.AddComponent<CanvasGroup>();

            float tabW = Mathf.Min(170f, (win.width - 120f) / MenuTitles.Length);
            int tabFont = tabW >= 125f ? 15 : 13; // the longest title (FÄHIGKEITEN) stays on one line on a 960-wide canvas
            for (int i = 0; i < MenuTitles.Length; i++)
            {
                int tab = i;
                bool active = i == _menuTab;
                var b = AshenUiTheme.MenuButton("Tab" + i, w, new Rect(16f + i * (tabW + 6f), 12f, tabW, 40f), UiText.T(MenuTitles[i]),
                    () => OpenMenu(tab), active ? new Color(0.62f, 0.38f, 0.16f, 1f) : new Color(0.24f, 0.19f, 0.14f, 1f), tabFont);
                if (active)
                {
                    var line = AshenUiTheme.Image("Active", b.transform, AshenUiTheme.Bar, AshenUiTheme.Ember, false);
                    AshenUiTheme.Place(line.rectTransform, new Rect(10f, 36f, tabW - 20f, 4f));
                }
            }
            AshenUiTheme.MenuButton("Close", w, new Rect(win.width - 60f, 12f, 44f, 40f), "✕", CloseMenu,
                new Color(0.45f, 0.17f, 0.13f, 1f), 18);
            var rule = AshenUiTheme.Image("Rule", w, AshenUiTheme.Bar, AshenUiTheme.BronzeDim, false);
            AshenUiTheme.Place(rule.rectTransform, new Rect(16f, 58f, win.width - 32f, 2f));

            Rect content = new Rect(16f, 68f, win.width - 32f, win.height - 84f);
            var body = AshenUiTheme.Node("Content", w);
            AshenUiTheme.Place(body, content);
            if (_menuTab == MenuCharacter) BuildCharacterTab(body, content.size);
            else if (_menuTab == MenuInventory) BuildInventoryTab(body, content.size);
            else if (_menuTab == MenuQuests) BuildQuestTab(body, content.size);
            else if (_menuTab == MenuCompanion) BuildCompanionTab(body, content.size);
            else if (_menuTab == MenuSkills) BuildSkillsTab(body, content.size);
            else if (_menuTab == MenuStats) BuildStatsTab(body, content.size);
            else BuildSettingsTab(body, content.size);
        }

        // ------------------------------------------------------------------ CHARACTER
        private void BuildCharacterTab(RectTransform body, Vector2 size)
        {
            var p = _game.Progression;
            float statsW = Mathf.Round(size.x * 0.36f);
            float slotsW = size.x - statsW - 12f;
            const float slot = 74f, gap = 10f;
            float colX0 = 0f, colX1 = slotsW - slot;
            float slotsTop = 8f;
            for (int i = 0; i < 4; i++)
            {
                EquipmentSlot(body, new Rect(colX0, slotsTop + i * (slot + gap + 14f), slot, slot), UiText.T(ArmorSlots[i]), i==1&&p.Woodland.ArmorCrafted?UiText.T("FELL\n10 %"):null, Color.white);
                bool weapon = i == 0;
                EquipmentSlot(body, new Rect(colX1, slotsTop + i * (slot + gap + 14f), slot, slot), UiText.T(TrinketSlots[i]),
                    weapon ? (p.Equipment.Weapon==null?"⚔\n+"+CombatRules.UpgradePoints(p):"⚔\n"+CombatRules.WeaponPower(p, p.Equipment.Weapon)) : i==1 ? (p.Equipment.Shield!=null ? UiText.T("SCHILD") : null) : i==2 ? p.EquippedNecklace?.Name : p.EquippedRing?.Name, weapon ? AshenUiTheme.Ember : Color.white);
            }

            Rect stage = new Rect(slot + 14f, 0f, slotsW - 2f * slot - 28f, size.y - 40f);
            var back = AshenUiTheme.Image("Stage", body, AshenUiTheme.Slot, new Color(0.85f, 0.85f, 0.85f, 1f));
            AshenUiTheme.Place(back.rectTransform, stage);
            var glow = AshenUiTheme.Image("Glow", back.transform, AshenUiTheme.Glow, new Color(1f, 0.45f, 0.15f, 0.20f));
            AshenUiTheme.Stretch(glow.rectTransform, 10f);
            var render = AshenUiTheme.Node("Hero", back.transform).gameObject.AddComponent<RawImage>();
            render.raycastTarget = false;
            AshenUiTheme.Stretch(render.rectTransform, 6f);
            render.texture = HeroPortrait();
            if (render.texture == null) render.color = Color.clear;
            var caption = AshenUiTheme.Label("Caption", body, 15, AshenUiTheme.Parchment, TextAnchor.MiddleCenter, FontStyle.Bold);
            AshenUiTheme.Place(caption.rectTransform, new Rect(stage.x, stage.yMax + 6f, stage.width, 30f));
            caption.text = UiText.T("STUFE ") + p.Level + "   ·   " + LocalizedChapterName(_game);

            var note = AshenUiTheme.Label("Note", body, 11, AshenUiTheme.Muted, TextAnchor.UpperCenter);
            AshenUiTheme.Place(note.rectTransform, new Rect(0f, size.y - 32f, slot * 1f + 6f, 32f));

            Rect stats = new Rect(size.x - statsW, 0f, statsW, size.y);
            var panel = AshenUiTheme.Frame("Stats", body, stats, "Werte");
            float y = 34f;
            System.Action<string, string> row = (k, v) =>
            {
                var kt = AshenUiTheme.Label("K", panel.transform, 13, AshenUiTheme.Muted, TextAnchor.MiddleLeft);
                AshenUiTheme.Place(kt.rectTransform, new Rect(16f, y, statsW * 0.58f, 20f)); kt.text = k;
                var vt = AshenUiTheme.Label("V", panel.transform, 13, AshenUiTheme.Parchment, TextAnchor.MiddleRight, FontStyle.Bold);
                AshenUiTheme.Place(vt.rectTransform, new Rect(statsW * 0.5f, y, statsW * 0.5f - 16f, 20f)); vt.text = v;
                y += 21f;
            };
            row("Leben", _game.PlayerHealth + " / " + _game.MaxPlayerHealth);
            row(UiText.T("Fokus"), _game.Resource + " / 100");
            row(UiText.T("Waffe / Verstärkung"), CombatRules.WeaponPower(p, p.Equipment.Weapon) + " / +" + CombatRules.UpgradePoints(p));
            row(UiText.T("Erfahrung bis Stufe ") + (p.Level + BigInteger.One), p.ExperienceToNextLevel.ToString());
            row(UiText.T("Besiegte Gegner"), p.LifetimeKills.ToString());
            row(UiText.T("Gesammelte Beute"), p.LootCollected.ToString());
            y += 6f;
            string[] mastery = { UiText.T("Macht"), UiText.T("Vitalität"), UiText.T("Entschlossenheit") };
            BigInteger[] ranks = { p.TotalMightRank, p.TotalVitalityRank, p.TotalResolveRank };
            bool canSpend = p.UnspentMasteryPoints > BigInteger.Zero;
            var head = AshenUiTheme.Label("MasteryHead", panel.transform, 13, AshenUiTheme.Bronze, TextAnchor.MiddleLeft, FontStyle.Bold);
            AshenUiTheme.Place(head.rectTransform, new Rect(16f, y, statsW - 32f, 20f));
            head.text = UiText.T("MEISTERSCHAFT  ·  ") + (canSpend ? "<color=#F7A23A>" + p.UnspentMasteryPoints + UiText.T(" Punkte frei</color>") : UiText.T("keine Punkte frei"));
            y += 24f;
            for (int i = 0; i < 3; i++)
            {
                int path = i;
                var kt = AshenUiTheme.Label("M", panel.transform, 13, AshenUiTheme.Muted, TextAnchor.MiddleLeft);
                AshenUiTheme.Place(kt.rectTransform, new Rect(16f, y, statsW * 0.5f, 26f)); kt.text = mastery[i];
                var vt = AshenUiTheme.Label("R", panel.transform, 13, AshenUiTheme.Parchment, TextAnchor.MiddleRight, FontStyle.Bold);
                AshenUiTheme.Place(vt.rectTransform, new Rect(statsW * 0.5f, y, statsW * 0.5f - 60f, 26f)); vt.text = UiText.T("Rang ") + ranks[i];
                var b = AshenUiTheme.MenuButton("Spend" + i, panel.transform, new Rect(statsW - 52f, y, 36f, 26f), "+",
                    () => SpendMasteryFromMenu((MasteryPath)path), new Color(0.58f, 0.34f, 0.12f, 1f), 16);
                b.interactable = canSpend;
                y += 30f;
            }
            y += 4f;
            var dh = AshenUiTheme.Label("DisciplineHead", panel.transform, 13, AshenUiTheme.Bronze, TextAnchor.MiddleLeft, FontStyle.Bold);
            AshenUiTheme.Place(dh.rectTransform, new Rect(16f, y, statsW - 32f, 20f)); dh.text = UiText.T("DISZIPLINEN  ·  Lernen durch Tun");
            y += 22f;
            for (int i = 0; i < 4; i++)
                // Under combat v2 the former guard practice is the healing mastery (owner 2026-11-23).
                row(_game.CombatV2 && i == 2 ? UiText.T("Heilkunst") : UiText.TitleCase(UiText.T(SkillLabels[i])),
                    UiText.T("Rang ") + p.PracticeLevel(i) + "  ·  " + p.PracticeExperience(i) + " EP");
        }

        private void EquipmentSlot(Transform parent, Rect r, string label, string content, Color accent)
        {
            var s = AshenUiTheme.Image("Slot_" + label, parent, AshenUiTheme.Slot, Color.white);
            AshenUiTheme.Place(s.rectTransform, r);
            if (content != null)
            {
                var g = AshenUiTheme.Image("Glow", s.transform, AshenUiTheme.Glow, new Color(accent.r, accent.g, accent.b, 0.35f));
                AshenUiTheme.Stretch(g.rectTransform, 4f);
                var t = AshenUiTheme.Label("Item", s.transform, 17, AshenUiTheme.Parchment, TextAnchor.MiddleCenter, FontStyle.Bold);
                AshenUiTheme.Stretch(t.rectTransform, 4f); t.text = content;
            }
            else
            {
                var t = AshenUiTheme.Label("Empty", s.transform, 22, new Color(1f, 1f, 1f, 0.12f), TextAnchor.MiddleCenter, FontStyle.Bold, false);
                AshenUiTheme.Stretch(t.rectTransform); t.text = "—";
            }
            var cap = AshenUiTheme.Label("Caption", parent, 11, AshenUiTheme.Bronze, TextAnchor.UpperCenter, FontStyle.Bold);
            AshenUiTheme.Place(cap.rectTransform, new Rect(r.x - 10f, r.yMax + 1f, r.width + 20f, 14f)); cap.text = label;
        }

        /// <summary>Spend through the same Core call as the HUD quick buttons, then persist and redraw.</summary>
        private void SpendMasteryFromMenu(MasteryPath path)
        {
            bool spent = _game.Progression.TrySpendMastery(path);
            SetMessage(() => spent ? UiText.T("Meisterschaft verteilt: ") + MasteryName(path) : UiText.T("Keine Meisterschaftspunkte frei."));
            if (spent) SaveCharacter();
            BuildMenu();
        }

        public static string MasteryName(MasteryPath path)
        { return path == MasteryPath.Might ? UiText.T("Macht") : path == MasteryPath.Vitality ? UiText.T("Vitalität") : UiText.T("Entschlossenheit"); }

        /// <summary>Render the actual hero (only its layer) into a texture for the character screen.</summary>
        private RenderTexture HeroPortrait()
        {
            if (_hero == null) return null;
            if (_portraitTexture == null)
            {
                _portraitTexture = new RenderTexture(512, 640, 24, RenderTextureFormat.ARGB32) { name = "ARE_HeroPortrait", antiAliasing = 2 };
                _portraitTexture.Create();
            }
            if (_portraitCamera == null)
            {
                var go = new GameObject("ARE_PortraitCamera");
                go.transform.SetParent(transform, false);
                _portraitCamera = go.AddComponent<Camera>();
                _portraitCamera.clearFlags = CameraClearFlags.SolidColor;
                _portraitCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _portraitCamera.fieldOfView = 30f; _portraitCamera.nearClipPlane = 0.05f; _portraitCamera.farClipPlane = 30f;
                _portraitCamera.cullingMask = 1 << PortraitLayer;
                _portraitCamera.targetTexture = _portraitTexture;
                _portraitCamera.depth = -10;
            }
            SetLayerRecursively(_hero, PortraitLayer);
            _portraitCamera.enabled = true;
            AimPortraitCamera();
            return _portraitTexture;
        }

        /// <summary>Frame the hero's actual rendered bounds (any model size) from the front, slightly above.</summary>
        private void AimPortraitCamera()
        {
            if (_portraitCamera == null || _hero == null) return;
            Vector3 forward = _hero.forward; forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.back;
            forward.Normalize();
            Bounds bounds = new Bounds(_hero.position + Vector3.up, new Vector3(0.6f, 1.8f, 0.6f));
            bool any = false;
            foreach (var r in _hero.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            float height = Mathf.Max(bounds.size.y, 0.8f) * 1.18f;
            float distance = height * 0.5f / Mathf.Tan(_portraitCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 target = bounds.center;
            _portraitCamera.transform.position = target + forward * distance + Vector3.up * height * 0.08f;
            _portraitCamera.transform.LookAt(target);
        }

        private void SetLayerRecursively(Transform root, int layer)
        {
            if (!_portraitOriginalLayers.ContainsKey(root)) _portraitOriginalLayers.Add(root, root.gameObject.layer);
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++) SetLayerRecursively(root.GetChild(i), layer);
        }

        private void RestorePortraitLayers()
        {
            if (_portraitCamera != null) _portraitCamera.enabled = false;
            foreach (var entry in _portraitOriginalLayers)
                if (entry.Key != null) entry.Key.gameObject.layer = entry.Value;
            _portraitOriginalLayers.Clear();
        }

        private void ClearPortraitVisuals()
        {
            RestorePortraitLayers();
            if (_portraitCamera != null) Destroy(_portraitCamera.gameObject);
            if (_portraitTexture != null) { _portraitTexture.Release(); Destroy(_portraitTexture); }
            _portraitCamera = null; _portraitTexture = null;
        }

        // ------------------------------------------------------------------ INVENTORY
        public static string ItemName(LootItem item)
        {
            string id = item.DefinitionId ?? "";
            string baseName = id.Contains("crown") ? "Kronensplitter" : id.Contains("iron") ? "Eisensplitter" : id.Contains("ash") ? "Aschensplitter" : "Splitter";
            return UiText.T(baseName);
        }

        /// <summary>Localized equipment text is derived from immutable definitions, not saved item IDs or German name strings.</summary>
        public static string LocalizedWeaponName(WeaponItem gear)
        {
            if (gear == null) return "";
            if (!UiText.English) return gear.DisplayName;
            string name = UiText.T(gear.Definition.Name);
            if (gear.Ordinal.IsZero || gear.Value == 0) return name;
            string[] suffixes = { "der Kraft", "der Eile", "der Wacht", "des Zehrens" };
            return name + " " + UiText.T(suffixes[(int)gear.Affix]);
        }

        public static string LocalizedAffixDescription(WeaponItem gear)
        {
            if (gear == null) return "";
            if (!UiText.English) return gear.AffixDescription;
            if (gear.Ordinal.IsZero || gear.Value == 0) return "";
            string Describe(WeaponAffix affix, int value)
            {
                string[] labels = { "Schaden +", "Abklingzeit −", "Schadensminderung +", "Lebensraub " };
                return UiText.T(labels[(int)affix]) +
                    (value / 100m).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " %";
            }
            return Describe(gear.Affix, gear.Value) + (gear.SecondValue > 0 ? "\n" + Describe(gear.SecondAffix, gear.SecondValue) : "");
        }

        public static string LocalizedJewelryName(JewelryItem piece)
        {
            if (piece == null) return "";
            string canonical = piece.Name;
            if (!UiText.English) return canonical;
            // Each canonical model is numbered; translate the kind, preserve its actual number.
            foreach (string prefix in new[] { "Ring ", "Halskette ", "Amulett " })
                if (canonical.StartsWith(prefix, System.StringComparison.Ordinal) &&
                    int.TryParse(canonical.Substring(prefix.Length), out int number) && number > 0)
                    return UiText.T(prefix) + canonical.Substring(prefix.Length);
            return UiText.T(canonical);
        }

        /// <summary>The four tiers of loot revision 2; revision 1 only knows the middle two.</summary>
        public static string RarityName(ItemRarity rarity)
        {
            return rarity == ItemRarity.Legendary ? UiText.T("Legendär") : rarity == ItemRarity.Rare ? UiText.T("Selten") : rarity == ItemRarity.Magic ? UiText.T("Magisch") : UiText.T("Gewöhnlich");
        }

        private void BuildInventoryTab(RectTransform body, Vector2 size)
        {
            var p = _game.Progression;
            var items = p.Items;
            var regional = OwnedRegionalRelics();
            int regionalStart = items.Count + (p.Equipment.FieldPauldronOwned ? 1 : 0);
            var jewelry = p.Jewelry.ToArray();
            int jewelryStart = regionalStart + regional.Count;
            int itemCount = jewelryStart + jewelry.Length;
            float detailW = Mathf.Round(size.x * 0.34f);
            float gridW = size.x - detailW - 14f;
            const int cols = InventoryColumns, rows = InventoryRows;
            float cell = Mathf.Floor(Mathf.Min((gridW - (cols - 1) * 8f) / cols, (size.y - 80f - (rows - 1) * 8f) / rows));

            var purse = AshenUiTheme.Label("Purse", body, 14, AshenUiTheme.Parchment, TextAnchor.MiddleLeft, FontStyle.Bold);
            AshenUiTheme.Place(purse.rectTransform, new Rect(0f, 0f, gridW, 28f));
            purse.text = UiText.T("<color=#F2C14E>●</color> Münzen ") + CoinDenominations.Format(p.Social.Coins) + UiText.T("      <color=#C9A26B>■</color> Proviant ") + p.Social.Provisions +
                UiText.T("      Gegenstände ") + itemCount;

            const int pageSize = InventoryPageSize;
            int pages = itemCount == 0 ? 1 : (itemCount - 1) / pageSize + 1;
            _inventoryPage = Mathf.Clamp(_inventoryPage, 0, pages - 1);
            int first = _inventoryPage * pageSize;
            _selectedItem = itemCount == 0 ? -1 : Mathf.Clamp(_selectedItem, first, Mathf.Min(itemCount - 1, first + pageSize - 1));
            var previous = AshenUiTheme.MenuButton("PreviousPage", body, new Rect(0, size.y - 32f, 90, 30), UiText.T("ZURÜCK"),
                () => { _inventoryPage--; _selectedItem = _inventoryPage * pageSize; BuildMenu(); }, fontSize: 12);
            previous.interactable = _inventoryPage > 0;
            var next = AshenUiTheme.MenuButton("NextPage", body, new Rect(gridW - 90, size.y - 32f, 90, 30), UiText.T("WEITER"),
                () => { _inventoryPage++; _selectedItem = _inventoryPage * pageSize; BuildMenu(); }, fontSize: 12);
            next.interactable = _inventoryPage < pages - 1;
            var pageLabel = AshenUiTheme.Label("Page", body, 12, AshenUiTheme.Muted, TextAnchor.MiddleCenter);
            AshenUiTheme.Place(pageLabel.rectTransform, new Rect(94, size.y - 32f, gridW - 188, 30));
            pageLabel.text = (_inventoryPage + 1) + " / " + pages;
            for (int i = 0; i < cols * rows; i++)
            {
                int index = first + i;
                Rect r = new Rect((i % cols) * (cell + 8f), 36f + (i / cols) * (cell + 8f), cell, cell);
                var s = AshenUiTheme.Image("Cell" + i, body, AshenUiTheme.Slot, Color.white);
                AshenUiTheme.Place(s.rectTransform, r);
                if (index >= itemCount) continue;
                bool shoulder = p.Equipment.FieldPauldronOwned && index == items.Count;
                bool isJewelry = index >= jewelryStart;
                bool localRelic = index >= regionalStart && !isJewelry;
                LootItem item = index < items.Count ? items[index] : null;
                Color rc = shoulder || localRelic || isJewelry ? AshenUiTheme.Bronze : AshenUiTheme.RarityColor(item.Rarity);
                var glow = AshenUiTheme.Image("Rarity", s.transform, AshenUiTheme.Glow, new Color(rc.r, rc.g, rc.b, index == _selectedItem ? 0.55f : 0.28f));
                AshenUiTheme.Stretch(glow.rectTransform, 3f);
                if (isJewelry)
                {
                    var label = AshenUiTheme.Label("Jewelry", s.transform, 12, rc, TextAnchor.MiddleCenter);
                    label.raycastTarget = false;
                    label.text = LocalizedJewelryName(jewelry[index-jewelryStart]);
                    AshenUiTheme.Stretch(label.rectTransform, 3f);
                }
                else if (localRelic) RegionalInventoryCell(s.transform, regional[index-regionalStart], cell);
                else if (shoulder)
                {
                    var icon = AshenUiTheme.Node("FieldPauldronIcon", s.transform).gameObject.AddComponent<RawImage>();
                    icon.raycastTarget = false;
                    icon.texture = Resources.Load<Texture2D>(FieldPauldronFolder + "Feldschulter_Icon");
                    AshenUiTheme.Stretch(icon.rectTransform, 3f);
                }
                else
                {
                    var gear = p.Equipment.ForItem(item);
                    if (gear?.Definition.InventoryIconKey != null)
                    {
                        var icon = AshenUiTheme.Node("GlutIcon", s.transform).gameObject.AddComponent<RawImage>();
                        icon.raycastTarget = false;
                        icon.texture = Resources.Load<Texture2D>("ARE/" + gear.Definition.InventoryIconKey);
                        AshenUiTheme.Stretch(icon.rectTransform, 3f);
                    }
                    else
                    {
                        var t = AshenUiTheme.Label("Glyph", s.transform, Mathf.RoundToInt(cell * 0.36f), rc, TextAnchor.MiddleCenter, FontStyle.Bold);
                        AshenUiTheme.Stretch(t.rectTransform);
                        t.text = gear == null ? "◆" : gear.Definition.Family == WeaponFamily.Shield ? "◈" : "⚔";
                    }
                    var v = AshenUiTheme.Label("Value", s.transform, 11, AshenUiTheme.Parchment, TextAnchor.LowerRight, FontStyle.Bold);
                    AshenUiTheme.Stretch(v.rectTransform, 5f); v.text = "+" + item.AffixValue;
                }
                var button = s.gameObject.AddComponent<Button>();
                s.raycastTarget = true;
                int pick = index;
                button.onClick.AddListener(() => { _selectedItem = pick; BuildMenu(); });
            }

            Rect detail = new Rect(size.x - detailW, 0f, detailW, size.y);
            var panel = AshenUiTheme.Frame("Detail", body, detail, UiText.T("Gegenstand"));
            var text = AshenUiTheme.Label("Text", panel.transform, 13, AshenUiTheme.Parchment, TextAnchor.UpperLeft);
            AshenUiTheme.Place(text.rectTransform, new Rect(16f, 36f, detailW - 32f, size.y - 52f));
            if (_selectedItem >= jewelryStart && _selectedItem < itemCount)
            {
                var piece = jewelry[_selectedItem - jewelryStart];
                bool equipped = p.EquippedRing == piece || p.EquippedNecklace == piece;
                string stat = new[]{ "Schaden", "Abklingzeit", "Schadensminderung", "Lebensraub" }[(int)piece.Affix];
                text.text = "<size=18><b>" + LocalizedJewelryName(piece) + "</b></size>\n\n" + UiText.T(stat) +
                    (piece.Affix == WeaponAffix.Haste ? " −" : " +") + (piece.BonusBp / 100m).ToString("0.##") + " %";
                AshenUiTheme.Place(text.rectTransform, new Rect(16, 36, detailW - 32, size.y - 92));
                AshenUiTheme.MenuButton("EquipJewelry", panel.transform, new Rect(16, size.y - 48, detailW - 32, 34),
                    equipped ? UiText.T("ABLEGEN") : UiText.T("ANLEGEN"), () =>
                    {
                        if (!_game.GameOver && p.ToggleJewelry(piece.Ordinal)) SaveCharacter();
                        BuildMenu();
                    }, fontSize: 13);
                return;
            }
            if (_selectedItem >= regionalStart && _selectedItem < jewelryStart)
            {
                RegionalInventoryDetail(panel.rectTransform, text, size, detailW, regional[_selectedItem-regionalStart]);
                return;
            }
            if (p.Equipment.FieldPauldronOwned && _selectedItem == items.Count)
            {
                bool equipped = p.Equipment.FieldPauldronEquipped;
                AshenUiTheme.Place(text.rectTransform, new Rect(16f, 36f, detailW - 32f, size.y - 92f));
                text.text = UiText.T("<size=18><b>Feldschulter der Heilerin</b></size>\nLinke Schulter · Gewandstück\n\n" +
                    "Ruß sitzt in den Kerben der drei Stahlplatten. Eine Kante hat das Tragen der Verwundeten blank gerieben.\n\n") +
                    (equipped ? UiText.T("Angelegt") : UiText.T("In der Tasche")) + UiText.T(" · Keine Kampfboni\nGeborgen beim ") + p.Equipment.FieldPauldronOrdinal + UiText.T(". Sieg.");
                AshenUiTheme.MenuButton("EquipFieldPauldron", panel.transform, new Rect(16, size.y - 48, detailW - 32, 34),
                    equipped ? UiText.T("ABLEGEN") : UiText.T("ANLEGEN"), ToggleFieldPauldron, fontSize: 13);
            }
            else if (itemCount == 0)
                text.text = UiText.T("Noch keine Beute.\n\nBesiege Gegner und hebe ihre Beute auf. Waffen kannst du hier vergleichen und ausrüsten.");
            else
            {
                LootItem item = items[_selectedItem < 0 ? items.Count - 1 : _selectedItem];
                string hex = ColorUtility.ToHtmlStringRGB(AshenUiTheme.RarityColor(item.Rarity));
                var gear=p.Equipment.ForItem(item);
                text.text = "<size=18><b><color=#" + hex + ">" + ItemName(item) + "</color></b></size>\n" +
                    "<color=#" + hex + ">" + RarityName(item.Rarity) + "</color>\n\n" +
                    UiText.T("Waffe <b>+") + item.AffixValue + UiText.T("</b>  <color=#A89A84>(dauerhaft eingesetzt)</color>\n\n") +
                    UiText.T("<color=#A89A84>Erbeutet beim ") + item.KillOrdinal + UiText.T(". Sieg.\nKennung ") + item.InstanceId.Substring(0, Mathf.Min(18, item.InstanceId.Length)) + "…</color>";
                if(gear!=null)
                {
                    bool equipped=p.Equipment.Weapon?.Ordinal==gear.Ordinal||p.Equipment.Shield?.Ordinal==gear.Ordinal;
                    var def=gear.Definition;
                    text.text="<size=18><b><color=#"+hex+">"+LocalizedWeaponName(gear)+"</color></b></size>\n"+RarityName(gear.Rarity)+" · "+UiText.T(def.FamilyName)+(def.TwoHanded?UiText.T(" · Zweihand"):"")+"\n\n"+
                        (def.Family==WeaponFamily.Shield?UiText.T("Schild: ")+(def.BasePower/100f).ToString("0.#")+UiText.T(" % Schadensminderung"): UiText.T("Grundschaden ")+CombatRules.WeaponPower(p, gear)+UiText.T("\nReichweite ")+(def.RangeMm/1000f).ToString("0.0")+UiText.T(" m · Tempo ")+(def.StrikeCooldown/10f).ToString("0.0")+" s")+"\n\n"+LocalizedAffixDescription(gear)+"\n\n"+(equipped?UiText.T("Angelegt"):UiText.T("Im Inventar"))+UiText.T("\nErbeutet beim ")+gear.Ordinal+UiText.T(". Sieg.");
                    bool companion=p.Companion.WeaponOrdinal==gear.Ordinal||p.Companion.ShieldOrdinal==gear.Ordinal;
                    if(companion)text.text+=UiText.T("\nBeim Jäger angelegt");
                    bool manage=_game.CanManageCompanionEquipment;
                    AshenUiTheme.Place(text.rectTransform,new Rect(16f,36f,detailW-32f,size.y-(manage?140f:100f)));
                    var equip=AshenUiTheme.MenuButton("EquipWeapon",panel.transform,new Rect(16,size.y-48,detailW-32,34),equipped?UiText.T("ABLEGEN"):UiText.T("AUSRÜSTEN"),()=>EquipInventoryItem(gear),fontSize:13);
                    equip.interactable=!companion;
                    if(manage)AshenUiTheme.MenuButton("CompanionEquip",panel.transform,new Rect(16,size.y-88,detailW-32,34),companion?UiText.T("VOM JÄGER NEHMEN"):UiText.T("DEM JÄGER GEBEN"),()=>EquipCompanionInventoryItem(gear),fontSize:12);
                }
            }
        }

        // A text viewport never covers adjacent actions. Short text needs no scroll handler.
        private static void FitMenuText(string viewportName, Rect area, float gap, params Text[] labels)
        {
            if (labels.Length == 0) return;
            float y = 0f;
            foreach (var label in labels)
            {
                var rect = label.rectTransform;
                AshenUiTheme.Place(rect, new Rect(area.x, area.y + y, area.width, 1f));
                rect.sizeDelta = MeasureMenuText(label, area.width);
                y += rect.sizeDelta.y + gap;
            }
            ScrollMenuRows(area, y - gap, labels, viewportName);
        }

        // The signed left bearing and the advance of a glyph are different. On a
        // fractional canvas the last glyph can cross the edge even after wrapping.
        // Measure the actual font at this density, without changing the displayed text.
        private static Vector2 MeasureMenuText(Text label, float width)
        {
            float scale = label.pixelsPerUnit;
            float line = Mathf.Ceil(label.fontSize * label.lineSpacing) + 2f;
            float height = Mathf.Ceil(label.preferredHeight) + 8f;
            using (var probe = new TextGenerator())
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    var settings = label.GetGenerationSettings(new Vector2(width, height));
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    if (!probe.Populate(label.text, settings)) break;
                    int count = probe.characterCountVisible;
                    float right = 0f, bottom = 0f;
                    foreach (var vertex in probe.verts)
                    {
                        right = Mathf.Max(right, vertex.position.x / scale);
                        bottom = Mathf.Max(bottom, -vertex.position.y / scale);
                    }
                    if (right > width && attempt < 7 && width > 2f * line)
                    {
                        width -= Mathf.Ceil((right - width) * scale + 1f) / scale;
                        continue;
                    }
                    height = Mathf.Max(height, Mathf.Ceil(bottom) + 8f);
                    settings = label.GetGenerationSettings(new Vector2(width, height));
                    if (probe.Populate(label.text, settings) && probe.characterCountVisible < count)
                        height += line;
                    break;
                }
            }
            return new Vector2(width, height);
        }

        // Keep each milestone and its separate checkmark in the same scrolling content.
        private static void ScrollMenuRows(Rect area, float total, Text[] labels, string viewportName = null)
        {
            // The quest report keeps its viewport even when every line fits on a tall screen.
            if (labels.Length == 0 || (viewportName == null && total <= area.height)) return;

            var view = AshenUiTheme.Image(viewportName ?? labels[0].name + "Viewport", labels[0].transform.parent, null, Color.clear, false);
            AshenUiTheme.Place(view.rectTransform, area);
            view.raycastTarget = total > area.height;
            var content = AshenUiTheme.Node("Content", view.transform);
            content.sizeDelta = new Vector2(area.width, total);
            foreach (var label in labels)
            {
                var rect = label.rectTransform;
                rect.SetParent(content, false);
                rect.anchoredPosition -= new Vector2(area.x, -area.y);
            }
            if (total <= area.height) return;
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32f;
            scroll.content = content;
            scroll.viewport = view.rectTransform;
        }

        // ------------------------------------------------------------------ QUESTS
        private void BuildQuestTab(RectTransform body, Vector2 size)
        {
            if (_filmPage >= 0) { BuildFilmPage(body, size); return; }
            var p = _game.Progression;
            float leftW = Mathf.Round(size.x * 0.55f);
            var active = AshenUiTheme.Frame("Active", body, new Rect(0f, 0f, leftW, size.y), UiText.T("Aktuelle Aufgabe"));
            var objective = AshenUiTheme.Label("Objective", active.transform, 17, AshenUiTheme.Parchment, TextAnchor.UpperLeft, FontStyle.Bold);
            objective.text = "<color=#F7A23A>◆</color> " + PresentedTrackerObjective();
            var where = AshenUiTheme.Label("Where", active.transform, 13, AshenUiTheme.Muted, TextAnchor.UpperLeft);
            objective.alignByGeometry = where.alignByGeometry = true;
            string last = MessageForDisplay;
            string clue = UiText.Dialogue(MillClue);
            if (clue != null && last != clue) last = clue + "\n" + last;
            where.text = UiText.T("Gebiet: ") + LocalizedChapterName(_game) + UiText.T("\nLetzte Nachricht: ") + last;
            const float top = 47f;
            float visible = size.y - top - (StoryJournalAvailable ? 72f : 18f);
            FitMenuText("QuestViewport", new Rect(18f, top, leftW - 36f, visible), 12f, objective, where);
            if (StoryJournalAvailable)
                AshenUiTheme.MenuButton("Journal", active.transform, new Rect(18f, size.y - 60f, leftW - 36f, 42f),
                    UiText.T("SPUREN UND ENTSCHEIDUNGEN ÖFFNEN"), () => { CloseMenu(); OpenStoryJournal(); },
                    new Color(0.55f, 0.32f, 0.12f, 1f), 15);

            float logWidth = size.x - leftW - 12f;
            var log = AshenUiTheme.Frame("Log", body, new Rect(leftW + 12f, 0f, logWidth, size.y), UiText.T("Meilensteine"));
            if (_entryProfile && !_storageFault && !_game.GameOver)
                AshenUiTheme.MenuButton("ChronicleFilms", log.transform, new Rect(logWidth - 109f, 3f, 102f, 40f),
                    UiText.English ? "FILMS" : "FILME", () => { _filmPage = 0; BuildMenu(); }, fontSize: 14);
            var entries = new List<Text>();
            float y = top;
            foreach (var entry in QuestMilestones(p))
            {
                var t = AshenUiTheme.Label("Entry", log.transform, 13, entry.Value ? AshenUiTheme.Parchment : AshenUiTheme.Muted, TextAnchor.UpperLeft, entry.Value ? FontStyle.Bold : FontStyle.Normal);
                t.alignByGeometry = true;
                // The fallback checkmark has a negative bearing at the start of a line.
                // Keep it centered in a separate gutter, also when a milestone wraps.
                var mark = AshenUiTheme.Label("QuestMark", log.transform, 13, AshenUiTheme.Muted, TextAnchor.MiddleCenter);
                AshenUiTheme.Place(mark.rectTransform, new Rect(12f, y, 24f, 22f));
                mark.text = entry.Value ? "<color=#8FD16A>✔</color>" : "<color=#6E6355>○</color>";
                float column = logWidth - 54f;
                AshenUiTheme.Place(t.rectTransform, new Rect(38f, y, column, 22f));
                t.text = entry.Key;
                float rowHeight = Mathf.Max(22f, Mathf.Ceil(t.preferredHeight) + 5f);
                t.rectTransform.sizeDelta = new Vector2(column, rowHeight);
                entries.Add(mark);
                entries.Add(t);
                y += rowHeight + 3f;
            }
            ScrollMenuRows(new Rect(12f, top, logWidth - 24f, visible), y - top - 3f, entries.ToArray());
            if (StoryJournalAvailable)
                AshenUiTheme.MenuButton("Chronicle", log.transform, new Rect(16f, size.y - 60f, logWidth - 32f, 42f),
                    UiText.T("ASCHENCHRONIK ÖFFNEN"), () => { CloseMenu(); OpenStoryJournal(showChronicle: true); }, fontSize: 15);
        }

        /// <summary>Milestones derived only from persisted Core progress flags.</summary>
        public static List<KeyValuePair<string, bool>> QuestMilestones(CharacterProgression p)
        {
            var list = new List<KeyValuePair<string, bool>>();
            System.Action<string, bool> add = (n, d) => list.Add(new KeyValuePair<string, bool>(d ? n : (UiText.English ? "Undiscovered" : "Unentdeckt"), d));
            add(UiText.T("Aus der Krypta entkommen"), p.EntryAct >= 2);
            add(UiText.T("Über Maras fehlende Rationen entschieden"), p.CampDecisionMade);
            add(UiText.T("Ilyans Geheimnis gehört"), p.HungerStage >= 1);
            add(UiText.T("Spuren an der Aschestraße"), p.HungerStage >= 2);
            add(UiText.T("Das Verletztenlager in der alten Mühle"), p.HungerStage >= 3);
            add(UiText.T("Über die Vorräte entschieden"), p.SupplyChoice != HungerChoice.Undecided);
            add(UiText.T("Der Jäger auf der Aschestraße"), p.Road.Started);
            add(UiText.T("Speicher und verborgene Krypta"), p.Investigation.Active || p.HungerStage >= 4);
            return list;
        }

        // ------------------------------------------------------------------ SETTINGS
        private void BuildSettingsTab(RectTransform body, Vector2 size)
        {
            float colW = Mathf.Round(size.x * 0.5f - 6f);
            var audio = AshenUiTheme.Frame("Audio", body, new Rect(0f, 0f, colW, size.y), UiText.T("Ton und Effekte"));
            var a = _atmosphere;
            if (a == null)
            {
                var none = AshenUiTheme.Label("None", audio.transform, 13, AshenUiTheme.Muted, TextAnchor.UpperLeft);
                AshenUiTheme.Place(none.rectTransform, new Rect(16f, 40f, colW - 32f, 40f)); none.text = UiText.T("Audio ist nicht initialisiert.");
            }
            else if (_menuCredits)
            {
                if (_audioCredits == null) _audioCredits = Resources.Load<TextAsset>("AshenAudioCredits");
                var credits = AshenUiTheme.Label("Credits", audio.transform, 11, AshenUiTheme.Muted, TextAnchor.UpperLeft);
                credits.text = _audioCredits != null ? _audioCredits.text : UiText.T("Credits fehlen.");
                FitMenuText("CreditsViewport", new Rect(16f, 36f, colW - 32f, size.y - 96f), 0f, credits);
                AshenUiTheme.MenuButton("Back", audio.transform, new Rect(16f, size.y - 54f, colW - 32f, 40f), UiText.T("ZURÜCK"),
                    () => { _menuCredits = false; BuildMenu(); });
            }
            else
            {
                string[] names = { UiText.T("Sprache"), UiText.T("Musik"), UiText.T("Umgebung / Kampf") };
                float[] values = { a.VoiceVolume, a.MusicVolume, a.EffectsVolume };
                int[] options = { 0, 1, 2 };
                for (int i = 0; i < 3; i++)
                {
                    int option = options[i];
                    float y = 40f + i * 52f;
                    var n = AshenUiTheme.Label("Name", audio.transform, 14, AshenUiTheme.Parchment, TextAnchor.MiddleLeft, FontStyle.Bold);
                    AshenUiTheme.Place(n.rectTransform, new Rect(16f, y, colW * 0.42f, 40f)); n.text = names[i];
                    var barBack = AshenUiTheme.Image("Bar", audio.transform, AshenUiTheme.Bar, new Color(0.1f, 0.08f, 0.06f, 1f));
                    AshenUiTheme.Place(barBack.rectTransform, new Rect(colW * 0.42f, y + 12f, colW * 0.34f, 16f));
                    var fill = FilledBar("Fill", barBack.transform, AshenUiTheme.Experience); fill.fillAmount = values[i];
                    AshenUiTheme.MenuButton("Step", audio.transform, new Rect(colW - 82f, y + 2f, 66f, 36f),
                        Mathf.RoundToInt(values[i] * 100f) + "%", () => { ChangeAudioOption(option); BuildMenu(); });
                }
                AshenUiTheme.MenuButton("Mute", audio.transform, new Rect(16f, 202f, colW - 32f, 40f),
                    a.Muted ? UiText.T("GESAMTER TON: AUS") : UiText.T("GESAMTER TON: AN"), () => { ChangeAudioOption(3); BuildMenu(); });
                AshenUiTheme.MenuButton("Particles", audio.transform, new Rect(16f, 250f, colW - 32f, 40f),
                    a.ReducedEffects ? UiText.T("PARTIKEL: REDUZIERT") : UiText.T("PARTIKEL: NORMAL"), () => { ChangeAudioOption(4); BuildMenu(); });
                AshenUiTheme.MenuButton("Credits", audio.transform, new Rect(16f, 298f, colW - 32f, 40f),
                    UiText.T("STIMMEN UND QUELLEN"), () => { _menuCredits = true; BuildMenu(); });
            }

            bool androidGraphics = Application.platform == RuntimePlatform.Android && !Application.isEditor;
            var view = AshenUiTheme.Frame("View", body, new Rect(colW + 12f, 0f, colW, size.y),
                androidGraphics && _menuGraphics ? (UiText.English ? "Graphics" : "Grafik") : UiText.T("Kamera und Steuerung"));
            if (androidGraphics && _menuGraphics)
            {
                BuildAndroidGraphicsOptions(view.transform, colW, size.y);
                BuildFehlerberichtRow(view.transform, colW, size.y);
                return;
            }
            AshenUiTheme.MenuButton("CameraAuto", view.transform, new Rect(16f, 40f, colW - 32f, 40f), UiText.T("KAMERA HINTER DEN HELDEN"),
                () => { ApplyCameraControl(2); SetMessage(() => UiText.T("Die Kamera steht wieder hinter dem Helden.")); });
            // Owner 2026-12-17: menus, buttons, hints and options in English; both words stay so either reader finds it.
            AshenUiTheme.MenuButton("Language", view.transform, new Rect(16f, 88f, colW - 32f, 40f),
                UiText.English ? "LANGUAGE / SPRACHE: ENGLISH" : "LANGUAGE / SPRACHE: DEUTSCH", ToggleLanguage);
            if (androidGraphics)
                AshenUiTheme.MenuButton("Graphics", view.transform, new Rect(16f, 136f, colW - 32f, 40f),
                    UiText.English ? "GRAPHICS" : "GRAFIK", () => { _menuGraphics = true; BuildMenu(); });
            var help = AshenUiTheme.Label("Help", view.transform, 13, AshenUiTheme.Muted, TextAnchor.UpperLeft);
            BuildFehlerberichtRow(view.transform, colW, size.y);
            help.text = Application.isMobilePlatform
                ? UiText.T("<b><color=#F3E5C8>Touch</color></b>\nLinks unten ziehen: bewegen\nRechts unten: Klinge und Fertigkeiten\nFreie Fläche ziehen: Kamera drehen\nZwei Finger: Kamera zoomen\nOben rechts: Held, Tasche, Quests, Optionen")
                : UiText.T("<b><color=#F3E5C8>Tastatur und Maus</color></b>\nWASD: bewegen    1–4: Fertigkeiten    E: aufheben\nF / V / B / H: grüßen, versorgen, angreifen, ausrauben\nK: Held    I: Tasche    L: Quests    O: Begleiter\nF8: Optionen    J: Spuren\nRechte Maustaste ziehen: Kamera drehen    Mausrad: Zoom\nEsc: Menü schließen");
            float helpTop = androidGraphics ? 184f : 140f;
            FitMenuText("HelpViewport", new Rect(16f, helpTop, colW - 32f, size.y - helpTop - 156f), 0f, help);
        }

        private static string GraphicsModeLabel(AndroidGraphicsMode mode) => mode switch
        {
            AndroidGraphicsMode.Low => UiText.English ? "LOW" : "NIEDRIG",
            AndroidGraphicsMode.Medium => UiText.English ? "MEDIUM" : "MITTEL",
            AndroidGraphicsMode.High => UiText.English ? "HIGH" : "HOCH",
            _ => "AUTO"
        };

        private void BuildAndroidGraphicsOptions(Transform view, float colW, float height)
        {
            AshenUiTheme.MenuButton("GraphicsBack", view, new Rect(16f, 40f, colW - 32f, 40f),
                UiText.T("ZURÜCK"), () => { _menuGraphics = false; BuildMenu(); });
            var selected = ReadAndroidGraphicsPreference();
            string[] names = QualitySettings.names;
            float w = Mathf.Floor((colW - 40f) * .5f);
            for (int i = 0; i <= 3; i++)
            {
                var mode = (AndroidGraphicsMode)i;
                var button = AshenUiTheme.MenuButton("Graphics" + mode, view,
                    new Rect(16f + (i % 2) * (w + 8f), 88f + (i / 2) * 48f, w, 44f),
                    GraphicsModeLabel(mode), () =>
                    {
                        if (StoreAndroidGraphicsPreference(mode))
                            SetMessage(() => UiText.English ? "Graphics choice saved. Applies after restart." : "Grafikauswahl gespeichert. Gilt nach Neustart.");
                        else
                            SetMessage(() => UiText.English ? "Graphics choice could not be saved." : "Grafikauswahl konnte nicht gespeichert werden.");
                        BuildMenu();
                    }, mode == selected ? new Color(.62f, .38f, .16f, 1f) : (Color?)null, 14);
                button.interactable = mode == AndroidGraphicsMode.Auto || AndroidGraphicsSettings.FindQualityIndex(names, mode) >= 0;
            }
            var details = AshenUiTheme.Label("GraphicsStatus", view, 13, AshenUiTheme.Muted, TextAnchor.UpperLeft);
            var active = ActiveAndroidGraphicsMode();
            var next = AndroidGraphicsSettings.ModeAt(names, AndroidGraphicsSettings.StartupQualityIndex(names, selected, SystemInfo.systemMemorySize));
            string activeLabel = active == AndroidGraphicsMode.Auto ? (UiText.English ? "CURRENT" : "AKTUELL") : GraphicsModeLabel(active);
            string nextLabel = next == AndroidGraphicsMode.Auto ? (UiText.English ? "CURRENT" : "AKTUELL") : GraphicsModeLabel(next);
            details.text = UiText.English
                ? "Active: " + activeLabel + " | Next start: " + nextLabel + "\nRestart the app to apply. High adds rendering load."
                : "Aktiv: " + activeLabel + " | Nächster Start: " + nextLabel + "\nApp neu starten. Hoch erhöht die Grafiklast.";
            FitMenuText("GraphicsViewport", new Rect(16f, 188f, colW - 32f, height - 344f), 0f, details);
        }

        /// <summary>Switches menus, buttons and hints between German and English; the HUD rebuilds on its next update.</summary>
        private void ToggleLanguage()
        {
            UiText.SetEnglish(!UiText.English);
            BuildMenu();
        }

        /// <summary>Issue #337: share, copy or clear the kept errors. Buttons as tall as the other menu buttons.</summary>
        private void BuildFehlerberichtRow(Transform view, float colW, float height)
        {
            string build = CurrentBuildIdentity();
            string title = UiText.English ? "Copy build ID" : "Build-ID kopieren";
            AshenUiTheme.MenuButton("BuildIDKopieren", view, new Rect(16f, height - 148f, colW - 32f, 44f),
                title + "  ·  " + build, () =>
                {
                    GUIUtility.systemCopyBuffer = build;
                    SetMessage(() => UiText.English ? "Build ID copied." : "Build-ID kopiert.");
                }, fontSize: 13);
            var status = AshenUiTheme.Label("FehlerberichtStatus", view, 13, AshenUiTheme.Parchment, TextAnchor.MiddleLeft, FontStyle.Bold);
            AshenUiTheme.Place(status.rectTransform, new Rect(16f, height - 96f, colW - 32f, 28f));
            int count = Fehler.Count;
            status.text = UiText.T("FEHLERBERICHT  ·  ") + (count == 0 ? UiText.T("keine Fehler gespeichert") : count == 1 ? UiText.T("1 Fehler gespeichert") : count + UiText.T(" Fehler gespeichert"));
            float w = Mathf.Floor((colW - 32f - 16f) / 3f);
            AshenUiTheme.MenuButton("FehlerberichtTeilen", view, new Rect(16f, height - 60f, w, 44f), UiText.T("TEILEN"), ShareFehlerbericht,
                new Color(0.55f, 0.32f, 0.12f, 1f), 13);
            AshenUiTheme.MenuButton("FehlerberichtKopieren", view, new Rect(24f + w, height - 60f, w, 44f), UiText.T("KOPIEREN"), CopyFehlerbericht, fontSize: 13);
            var clear = AshenUiTheme.MenuButton("FehlerberichtLoeschen", view, new Rect(32f + 2f * w, height - 60f, w, 44f), UiText.T("LÖSCHEN"), ClearFehlerbericht,
                new Color(0.45f, 0.17f, 0.13f, 1f), 13);
            clear.interactable = count > 0;
        }

        /// <summary>Keep the portrait camera aimed while the character screen is visible.</summary>
        private void UpdateMenu()
        {
            if (MenuOpen && (_menuScreenSize != new Vector2(HudScreenWidth, HudScreenHeight) ||
                _menuSafeArea != CurrentHudLayout().SafeArea)) { BuildMenu(); return; }
            if (_menuTab == MenuCharacter) AimPortraitCamera();
            else if (_portraitCamera != null && _portraitCamera.enabled) _portraitCamera.enabled = false;
        }
    }
}
