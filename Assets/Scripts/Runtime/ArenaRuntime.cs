using System;
using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using Input = AreArpg.UnityClient.PlayerDevice;

namespace AreArpg.UnityClient
{
    /// <summary>Presentation and input only. The Unity physics engine never decides gameplay outcomes.</summary>
    public sealed partial class ArenaRuntime : MonoBehaviour
    {
        /// <summary>Read the existing authoritative simulation for editor diagnostics.</summary>
        public ArenaSimulation Simulation => _game;
        private const ulong DemoSeed = 0xA11CE2026UL;
        private bool _entryProfile;
        // Licensed resource packs are installed independently of the public source checkout.
        private void EnableInstalledJewelry()
        {
            foreach (string key in JewelryItem.ModelKeys)
                if (Resources.Load<GameObject>("ARE/Visuals/Jewelry/" + key) == null) return;
            _game.Progression.EnableJewelryDrops();
        }

        internal static LootCatalog InstalledEquipmentCatalog()
        {
            if (Resources.Load<TextAsset>("ARE/GearBanks/glut") == null) return LootCatalog.Version2;
            if (Resources.Load<TextAsset>("ARE/GearBanks/schwarz") == null) return LootCatalog.Version3;
            foreach (var weapon in WeaponCatalog.CryptWeapons)
                if (!PassiveArtVisuals.Has(weapon.VisualKey)) return LootCatalog.Version4;
            return LootCatalog.Version5;
        }
        private bool _regionalSaveSlot;
        // The PlayMode fixture sets this before Awake, including tests hosted in a player.
        [System.NonSerialized] internal string EditorTestSaveKey;
        private string LegacyCharacterKey
        {
            get
            {
                if (!string.IsNullOrEmpty(EditorTestSaveKey)) return EditorTestSaveKey;
                return OpenWorldPilotActivation.UsesPrivateSaveSlot ? (_entryProfile ? "ARE_OPENWORLD_PILOT_entry_v1" : "ARE_OPENWORLD_PILOT_character_ac1") : (_entryProfile ? "ARE_ARPG_entry_v1" : "ARE_ARPG_character_ac1");
            }
        }
        private string CharacterSaveKey => _regionalSaveSlot ? LegacyCharacterKey + "_regional_v1" : LegacyCharacterKey;
        private string CharacterBackupKey { get { return CharacterSaveKey + "_backup"; } }
        private const int CatchUpLimit = 5;
        private const float TickSeconds = ArenaSimulation.TickMs / 1000f;

        private ArenaSimulation _game;
        private float _accumulator;
        private Transform _hero;
        private Camera _camera;
        private ArenaCameraRig _cameraRig;
        private readonly List<Transform> _chapterScenery = new List<Transform>();
        // Read-only projection index; SocialLedger exclusively owns the stock.
        private readonly List<Transform> _campRationVisuals = new List<Transform>();
        private Light _sun;
        private RiftPresentation _riftPresentation;
        private LineRenderer _bossWarning;
        private Material _bossWarningMaterial;
        private const float DaisZ = 12f;
        private const float DaisRadius = 2.25f;
        private const float DaisCenterHeight = .22f;
        private const float DaisHalfHeight = .33f;
        private readonly Dictionary<int, Transform> _monsterVisuals = new Dictionary<int, Transform>();
        private readonly Dictionary<int, Transform> _lootVisuals = new Dictionary<int, Transform>();
        private readonly HashSet<int> _stationaryLootVisuals = new HashSet<int>();
        private readonly Dictionary<int, Transform> _npcVisuals = new Dictionary<int, Transform>();
        private readonly Dictionary<int, Transform> _npcBlowWarnings = new Dictionary<int, Transform>();
        private readonly Dictionary<Transform, Animator[]> _actorAnimations = new Dictionary<Transform, Animator[]>();
        private readonly Queue<KeyValuePair<int, NpcAction>> _pendingNpcActions = new Queue<KeyValuePair<int, NpcAction>>();
        private Animator[] _heroMeleeAnimations = new Animator[0];
        private readonly StandingMeleeChain _meleeChain = new StandingMeleeChain();
        private EntryWeaponGrip _chainGrip;
        private readonly Queue<PendingSkillIntent> _pendingSkills = new Queue<PendingSkillIntent>();
        private bool _pendingPickup;
        private bool _pendingLantern;
        // Combat v2 (issue #127): dodge and flask are queued like skills; SCHUTZ is held by a finger, a mouse or key 3.
        private bool _pendingDodge, _pendingFlask, _pendingHeal, _guardMouse;
        /// <summary>Practice ranks before a combat-v2 tick: a hit trains on its impact tick, inside the step.</summary>
        private readonly System.Numerics.BigInteger[] _practiceBefore = new System.Numerics.BigInteger[SkillCatalog.Count];
        private int _guardFinger = -1;
        private long _moveWorldX, _moveWorldZ;
        private bool _pendingCampDonation;
        private bool _pendingTakeRation;
        /// <summary>Presentation-only confirmation window for the theft button; never saved or read by the Core.</summary>
        private float _takeRationArmedUntil = -1f;
        /// <summary>Theft confirmation window on the game clock (equal to real time in play; timeScale never changes).</summary>
        private bool TakeRationArmed { get { return _takeRationArmedUntil >= Time.time; } }
        private readonly Queue<MasteryPath> _pendingMastery = new Queue<MasteryPath>();
        private readonly ArenaHudTouchCapture _movementTouch = new ArenaHudTouchCapture();
        private bool _storageFault;
        private bool _appPaused, _appUnfocused;
        private Transform _worldPassage;
        private bool _passageAnnounced;
        private float _regionFade;
        private string _message = "Erkunde die Krypta. Was du tust, darin wirst du besser.";
        private string _messageSource, _messageEnglish;

        private string MessageForDisplay => UiText.English && _message == _messageSource && _messageEnglish != null
            ? _messageEnglish : UiText.Dialogue(_message ?? "");

        private void SetCanonicalMessage(string canonical)
        {
            _message = canonical;
            _messageSource = _messageEnglish = null;
        }

        // Capture both readings at the same event, before Core state moves on. The German field is never overwritten by English.
        private void SetMessage(Func<string> presentation)
        {
            string canonical = UiText.RenderInLanguage(false, presentation);
            string english = UiText.RenderInLanguage(true, presentation);
            _message = _messageSource = canonical;
            _messageEnglish = english == canonical ? UiText.RenderInLanguage(true, () => UiText.Dialogue(canonical ?? "")) : english;
        }

        private void AppendMessage(Func<string> suffix)
        {
            SetMessage(() => MessageForDisplay + suffix());
        }

        private GUIStyle _labelStyle;
        private GUIStyle _smallStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallInAnyScene()
        {
            string path = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (path != "Assets/Scenes/AshenEntry.unity" && path != "Assets/Scenes/Arena.unity") return;
            if (FindObjectOfType<ArenaRuntime>() != null) return;
            new GameObject("ARE_ARPG_Runtime").AddComponent<ArenaRuntime>();
        }

        // One owner-authorised restart for the Android test update. The private
        // pilot uses a different application identity and never owns these slots.
        private static bool PrepareTestCheckpoints(string package, string version, string prefix)
        {
            if (package != "com.ouroboroscollective.areashencrypt" || version != "1.0.21") return true;
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(prefix) || !prefix.StartsWith("QA_", StringComparison.Ordinal))
                throw new InvalidOperationException("Isolated checkpoint keys required in the editor.");
#endif
            const string reset = "ARE_ARPG_test_reset_1_0_21";
            string marker = prefix + reset;
            if (PlayerPrefs.HasKey(marker)) return PlayerPrefs.GetInt(marker, 0) == 1;
            try
            {
                string entry = prefix + "ARE_ARPG_entry_v1", arena = prefix + "ARE_ARPG_character_ac1";
                string[] slots = { entry, entry + "_regional_v1", arena, arena + "_regional_v1" };
                foreach (string slot in slots)
                {
                    PlayerPrefs.DeleteKey(slot);
                    PlayerPrefs.DeleteKey(slot + "_backup");
                }
                foreach (string slot in slots)
                    if (PlayerPrefs.HasKey(slot) || PlayerPrefs.HasKey(slot + "_backup")) return false;

                // Commit the marker and deletions together, before loading or
                // writing any new progress. A new install needs the marker too.
                PlayerPrefs.SetInt(marker, 1);
                PlayerPrefs.Save();
                return PlayerPrefs.GetInt(marker, 0) == 1;
            }
            catch (PlayerPrefsException) { return false; }
        }

        /// <summary>Load only an independently verified character save and install its real chapter projection.</summary>
        private void Awake()
        {
            StartupDiagnostics.Begin();
            StartupDiagnostics.Mark(StartupStage.AwakeStarted);
            InstallFehlerbericht(); // first, so errors while loading are kept too (#337)
            Application.lowMemory += OnLowMemory; // open beta 2026-12-16: keep the progress before Android ends the app
            _entryProfile = gameObject.scene.name == "AshenEntry";
            Application.targetFrameRate = 60;
            ApplyAndroidHints();
            try { _journeyMaps=LoadJourneyMaps(); }
            catch (Exception e) when(e is FormatException || e is ArgumentException) { Debug.LogError("Journey map validation failed: "+e.Message); }
            CharacterProgression saved = null;
            bool checkpointsReady = true;
#if UNITY_ANDROID && ASHEN_OPEN_WORLD_PALLISADE && !UNITY_EDITOR && ASHEN_APPROVED_TEST_RESET_1_0_21
            // Explicit separate test-release consent required; never use save deletion for exterior acceptance.
            if (string.IsNullOrEmpty(EditorTestSaveKey) && OpenWorldPilotRuntimeEnabled)
                checkpointsReady = PrepareTestCheckpoints(Application.identifier, Application.version, "");
#endif
            // An older player can continue its last compatible checkpoint without overwriting a regional visit.
            _regionalSaveSlot = PlayerPrefs.HasKey(LegacyCharacterKey + "_regional_v1") || PlayerPrefs.HasKey(LegacyCharacterKey + "_regional_v1_backup");
            bool hadSave = !string.IsNullOrEmpty(PlayerPrefs.GetString(CharacterSaveKey, "")) ||
                !string.IsNullOrEmpty(PlayerPrefs.GetString(CharacterBackupKey, ""));
            if (!checkpointsReady || !TryLoadCharacter(out saved))
            {
                _storageFault = true;
                SetCanonicalMessage("Character save is invalid. Back it up before recovery; gameplay locked.");
                Debug.LogError("ARPG character save could not be validated; refusing to overwrite character progress.");
            }
            // The chosen slot is valid. Do not retry its backup or migrate a save the active build cannot project.
            if (!_storageFault && saved != null && (saved.PilotRedCryptTechnicalRun != null ||
                (saved.RequiresOpenWorldRuntime && !OpenWorldPilotRuntimeEnabled)))
            {
                _storageFault = true;
                saved = null;
                SetCanonicalMessage("This save needs a compatible Open World build. Progress is locked.");
                Debug.LogError("ARPG active journey requires a different runtime. Both save slots are preserved.");
            }
            // The parked village can still belong to a pre-Forge checkpoint.
            // Keep its actor owner through a mid-passage reload, or the arrival
            // scene becomes due again and the saved gate is no longer valid.
            if (!_storageFault && saved != null && !saved.PilgrimWalk.HasValue) saved.Social.EnableForge();
            // Combat v2 (issue #127, owner 2026-11-23): new games start with it; an older save moves over once, explicitly.
            bool combatMoved = !_storageFault && saved != null && _entryProfile && saved.UseCombatV2() && hadSave;
            _game = new ArenaSimulation(saved?.ResourceLandRoute?.VillageSeed ?? saved?.OpenWorldPilotTransit?.Seed ?? saved?.HealthCheckpointSeedOr(DemoSeed) ?? DemoSeed, saved,
                saved != null ? saved.UnlockedCryptDepth : System.Numerics.BigInteger.One, InstalledEquipmentCatalog(), PlayJourneyMaps);
            if (!_storageFault && !_game.ResumeHealthCheckpoint())
            {
                _storageFault = true;
                Debug.LogError("Combat health checkpoint does not match the loaded encounter.");
            }
            if (!_storageFault)
            {
                ArmPilotCityDepartureFromLoadedAnchor();
                _game.Progression.Equipment.Enable(_game.Progression);
                EnableInstalledJewelry();
            }
            _savedWeaponLevels = WeaponLevelSum(_game.Progression);
            _savedJewelryCount = _game.Progression.Jewelry.Count;
            if (_game.IsVillage)
                SetMessage(() => UiText.T("Aschengrenze: Lager, Wache und Nordpass. Deine Taten bleiben in Erinnerung."));
            if (_game.Progression.EntryAct == 1)
                SetCanonicalMessage(CourtLore.Prologue);
            if (_game.Progression.EntryAct == 2)
                SetMessage(() => PresentedTrackerObjective());
            if (_game.Progression.HungerStage > 0) SetMessage(() => PresentedTrackerObjective());
            if (combatMoved)
            {
                SetMessage(() => UiText.T("Neues Kampfgefühl: SCHUTZ halten blockt, AUSWEICHEN rollt dich weg, TRANK heilt nach kurzem Ansetzen. Freies Heilen gibt es nicht mehr; ") +
                    UiText.T("deine bisherige Schutz-Übung bleibt erhalten und zählt jetzt als Heilkunst, die Orsel an der Mühle lehrt."));
                SaveCharacter();
            }
            StartupDiagnostics.Mark(StartupStage.SaveAndCoreReady);
            StartupDiagnostics.Mark(StartupStage.BuildWorldStarted);
            BuildWorld();
            StartupDiagnostics.Mark(StartupStage.BuildWorldReady);
            StartupDiagnostics.Mark(StartupStage.SkyStarted);
            InitializeWorldSky();
            StartupDiagnostics.Mark(StartupStage.SkyReady);
            StartupDiagnostics.Mark(StartupStage.HorizonStarted);
            if (_entryProfile) WorldHorizon.Attach(this, _hero);
            StartupDiagnostics.Mark(StartupStage.HorizonReady);
            StartupDiagnostics.Mark(StartupStage.PostProcessStarted);
            InitializePostProcessing();
            StartupDiagnostics.Mark(StartupStage.PostProcessReady);
            // A camera can submit a frame after Awake but before the first Update.
            UpdateHud();
            OpenExteriorTrace(Application.persistentDataPath);
            StartupDiagnostics.Mark(StartupStage.ResumeWorldStarted);
            ResumeResourceLand();
            PresentExterior();
            StartupDiagnostics.Mark(StartupStage.ResumeWorldReady);
            StartupDiagnostics.Mark(StartupStage.AwakeReady);
#if UNITY_ANDROID && !UNITY_EDITOR
            StartCoroutine(StartupDiagnostics.EndOfFirstFrame());
#endif
        }

        /// <summary>Load only the selected entry or legacy slot through the existing verified persistence contract.</summary>
        private bool TryLoadCharacter(out CharacterProgression saved)
        {
            saved = null;
            string primary = PlayerPrefs.GetString(CharacterSaveKey, "");
            string backup = PlayerPrefs.GetString(CharacterBackupKey, "");
            if (!_regionalSaveSlot && string.IsNullOrEmpty(primary) && string.IsNullOrEmpty(backup))
            {
                // #277: a new hero sets out with one heal charge in his flask.
                saved = _entryProfile ? CharacterProgression.NewEntryGame() : new CharacterProgression();
                return true;
            }
            if ((!_regionalSaveSlot || primary.StartsWith("AC23|", StringComparison.Ordinal)) &&
                CharacterProgression.TryLoad(primary, _journeyMaps, out saved)) return true;
            // A failed journey checkpoint (AC20, also inside an AC21 weapon-skill wrapper) may only fall back to another
            // journey checkpoint that validates against the bound map catalog. An older backup would silently drop
            // journey progress and later overwrite it.
            bool journeyCheckpoint = CharacterProgression.MayHoldJourneyProgress(primary);
            if ((!_regionalSaveSlot || backup.StartsWith("AC23|", StringComparison.Ordinal)) &&
                (!journeyCheckpoint || CharacterProgression.MayHoldJourneyProgress(backup)) &&
                CharacterProgression.TryLoad(backup, _journeyMaps, out saved)) return true;
            saved = null;
            return false;
        }

        /// <summary>Sum of all weapon skill levels at the last save or load. A different sum is a level-up (an
        /// attack or a shield block) that must reach the save slot even when nothing died.</summary>
        private int _savedWeaponLevels;
        private int _savedJewelryCount;

        private static int WeaponLevelSum(CharacterProgression progress)
        {
            var families = WeaponMasteryRules.TrainedFamilies;
            int sum = 0;
            for (int i = 0; i < families.Count; i++) sum += progress.WeaponMastery.Level(families[i]);
            return sum;
        }

        private void SaveWeaponLevelUps()
        {
            if (_game != null && !_storageFault && WeaponLevelSum(_game.Progression) != _savedWeaponLevels) SaveCharacter();
        }

        /// <summary>Persist the active Core progression; gameplay data never comes from visual state.</summary>
        private void SaveCharacter()
        {
            if (_game != null) SaveCharacter(_game.Progression);
            // Whatever asked for it, this wrote the current Wildwood route too.
            _resourceUnsaved = false;
        }

        /// <summary>Verify the stored checkpoint before permitting a world transition.</summary>
        private void SaveCharacter(CharacterProgression progress)
        {
            if (_storageFault || progress == null) return;
            // An existing save point also records the Wildwood's sky time; idle sky ticks alone never save.
            if (_game != null && ReferenceEquals(progress, _game.Progression) && _game.ActiveResourceLand != null)
                _game.ActiveResourceLand.RecordSkyAtCheckpoint();
            string next = _game != null && ReferenceEquals(progress, _game.Progression) ? _game.SaveHealthCheckpoint() : progress.SaveString();
            WriteCharacterCheckpoint(progress, next);
        }

        private void WriteCharacterCheckpoint(CharacterProgression progress, string next)
        {
            if (next.StartsWith("AC23|", StringComparison.Ordinal)) _regionalSaveSlot = true;
            string primary = PlayerPrefs.GetString(CharacterSaveKey, "");
            string backup = PlayerPrefs.GetString(CharacterBackupKey, "");
            bool rotate = CharacterProgression.TryLoad(primary, _journeyMaps, out _);
            if (rotate)
                PlayerPrefs.SetString(CharacterBackupKey, primary);
            PlayerPrefs.SetString(CharacterSaveKey, next);
            PlayerPrefs.Save();
            string persisted = PlayerPrefs.GetString(CharacterSaveKey, "");
            if (!string.Equals(persisted, next, StringComparison.Ordinal) ||
                !CharacterProgression.TryLoad(persisted, _journeyMaps, out var verified) ||
                verified.StableHash != progress.StableHash)
            {
                _storageFault = true;
                // A later restart must not enter a destination that this transition failed to verify.
                RestoreCheckpointSlot(CharacterSaveKey, primary);
                if (rotate) RestoreCheckpointSlot(CharacterBackupKey, backup);
                PlayerPrefs.Save();
                Debug.LogError("ARPG character save readback failed; no further overwrites allowed.");
                ReportNeuroSave(false);
                return;
            }
            ReportNeuroSave(true);
            _savedWeaponLevels = WeaponLevelSum(progress);
            _savedJewelryCount = progress.Jewelry.Count;
        }

        private static void RestoreCheckpointSlot(string key, string checkpoint)
        {
            if (string.IsNullOrEmpty(checkpoint)) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, checkpoint);
        }

        private void OnApplicationPause(bool paused)
        {
            _appPaused = paused;
            TracePause(paused);
            if (_atmosphere != null) _atmosphere.Suspend(_appPaused || _appUnfocused);
            if (paused)
            {
                _resourceTouch.Reset();
                _pilotReturnRequested = false;
                ReleasePresentationTouches();
                ReleaseVillageBoardScroll(false);
                SaveCharacter();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            _appUnfocused = !focused;
            if (_atmosphere != null) _atmosphere.Suspend(_appPaused || _appUnfocused);
            if (!focused) { _resourceTouch.Reset(); _pilotReturnRequested = false; ReleasePresentationTouches(); ReleaseVillageBoardScroll(false); }
            else ReapplyAndroidGameMode();
        }

        private void CancelPendingCombatInput()
        {
            _pendingSkills.Clear();
            _meleeChain.Clear();
            ClearCombatSelection();
        }

        /// <summary>Discard interrupted gestures without changing chosen zoom or character progression.</summary>
        private void ReleasePresentationTouches()
        {
            CancelPendingCombatInput();
            _villageBridgeStep = null;
            if (_forestBridgeStep != null)
            {
                _forestBridgeStep = null;
                _resourceBusy = false;
            }
            _movementTouch.Reset();
            _orbitMouseHeld = false;
            if (_cameraRig != null) _cameraRig.ClearTouches();
        }

        private void OnApplicationQuit()
        {
            SaveCharacter();
        }

        private static Material Material(Color color, float metallic = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            return material;
        }

        /// <summary>The material the last <see cref="Shape"/> call created for its figure, or null when the figure got a shared one.</summary>
        private static Material _lastShapeMaterial;

        /// <summary>Create a projection host and remove its physics component; Core collision remains authoritative.</summary>
        private static Transform Shape(PrimitiveType primitive, string label, Vector3 position,
            Vector3 size, Color color, float metallic = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(primitive);
            go.name = label;
            go.transform.position = position;
            go.transform.localScale = size;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) collider.enabled = false; // Collision is handled by ArenaSimulation.
            Renderer renderer = go.GetComponent<Renderer>();
            _lastShapeMaterial = null;
            if (renderer != null && !WorldSurfacePresentation.TryApply(renderer, label))
                renderer.sharedMaterial = _lastShapeMaterial = Material(color, metallic);
            return go.transform;
        }

        /// <summary>Build passive Unity scenery around the single canonical ArenaSimulation.</summary>
        private void BuildWorld()
        {
            // Scene objects are rebuilt even when the saved area and clock phase are unchanged.
            _worldSkyArea = int.MinValue;
            _worldSkyPhase = ulong.MaxValue;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.27f, 0.30f, 0.39f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.055f, 0.067f, 0.09f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.014f;
            BuildChapterScenery();
            RefreshResourceLandGate();
            BuildPlacedLayer();
            BuildVillageEconomy();
            BuildRegionalDetails();
            BuildRegionalWorker();
            BuildVillageLights();

            var lightGo = new GameObject("ARE Moonlight");
            Light sun = lightGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.65f, 0.76f, 1f);
            sun.intensity = 1.15f;
            sun.transform.rotation = Quaternion.Euler(50f, -28f, 0f);
            _sun = sun;
            ApplyEntryLighting();

            _hero = Shape(PrimitiveType.Capsule, "Wanderer", new Vector3(0f, 1.05f, 0f),
                new Vector3(0.85f, 1.05f, 0.85f), new Color(0.20f, 0.54f, 0.71f), 0.65f);
            if (!_entryProfile || !PassiveArtVisuals.TryBindGrounded(_hero, "EntryHero", 0f))
                PassiveArtVisuals.TryBind(_hero, "Hero");
            RegisterActorMotion(_hero);
            Transform blade = Shape(PrimitiveType.Cube, "Wanderer's sword", Vector3.zero,
                new Vector3(0.16f, 1.2f, 0.14f), new Color(0.83f, 0.77f, 0.59f), 0.7f);
            blade.SetParent(_hero, false);
            blade.localPosition = new Vector3(0.85f, 0.12f, 0.1f);
            blade.localRotation = Quaternion.Euler(0f, 0f, -22f);
            bool handWeapon = _entryProfile && _heroMeleeAnimations.Length > 0 && PassiveArtVisuals.TryBind(blade, "EntryWeapon");
            if (!handWeapon) PassiveArtVisuals.TryBind(blade, "Sword");
            if (_entryProfile && _heroMeleeAnimations.Length > 0)
                foreach (var socket in _hero.GetComponentsInChildren<Transform>(true))
                    if (socket.name == "EntryWeaponSocket")
                    {
                        Vector3 size = handWeapon ? Vector3.one : blade.lossyScale;
                        blade.SetParent(socket, false);
                        blade.localPosition = Vector3.zero; blade.localRotation = Quaternion.identity;
                        Vector3 parentScale = socket.lossyScale;
                        blade.localScale = new Vector3(size.x / parentScale.x, size.y / parentScale.y, size.z / parentScale.z);
                        break;
                    }
            _weaponHost=blade; foreach(Transform part in blade)_starterWeaponParts.Add(part);
            UpdateEquipmentPresentation();
            foreach (MonsterState monster in _game.Monsters) SpawnMonster(monster);
            BuildNpcVisuals();

            _camera = Camera.main;
            if (_camera == null)
            {
                GameObject camGo = new GameObject("ARPG Isometric Camera");
                camGo.tag = "MainCamera";
                _camera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            _camera.fieldOfView = 48f;
            _camera.nearClipPlane = _entryProfile ? 0.12f : 0.3f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.055f, 0.067f, 0.09f);
            _cameraRig = _camera.GetComponent<ArenaCameraRig>();
            if (_cameraRig == null) _cameraRig = _camera.gameObject.AddComponent<ArenaCameraRig>();
            _cameraRig.Configure(_hero, _entryProfile);
            InitializeAtmosphere();
        }

        /// <summary>Lighting is presentation only, with a warm village and readable cool vault.</summary>
        private void ApplyEntryLighting()
        {
            if (_sun == null) return;
            if (_game.ChapterId == 2)
            {
                _sun.color = new Color(1f, .52f, .31f);
                _sun.intensity = 1.35f;
                if (_entryProfile) _sun.shadows = LightShadows.Soft;
                return;
            }
            if (!_entryProfile)
            {
                _sun.color = new Color(.65f, .76f, 1f);
                _sun.intensity = 1.15f;
                return;
            }
            if (_game.InRavenRefuge)
            {
                _sun.color=new Color(.57f,.62f,.72f);_sun.intensity=.22f;_sun.shadows=LightShadows.None;
                return;
            }
            bool warm = _game.IsVillage || _game.Progression.EntryAct == 5;
            _sun.color = warm ? new Color(1f, .91f, .76f) : new Color(.63f, .73f, 1f);
            _sun.intensity = _game.IsVillage ? 1.6f : _game.Progression.EntryAct >= 5 ? 1.2f : .9f;
            _sun.shadows = LightShadows.Soft;
        }

        /// <summary>Cache supported animator parameters once per private actor, outside per-frame allocations.</summary>
        private void RegisterActorMotion(Transform root)
        {
            if (!_entryProfile) return;
            var supported = new List<Animator>();
            foreach (var animator in root.GetComponentsInChildren<Animator>(true))
                foreach (var parameter in animator.parameters)
                    if (parameter.name == "MoveMagnitude" && parameter.type == AnimatorControllerParameterType.Float)
                    { supported.Add(animator); break; }
            _actorAnimations[root] = supported.ToArray();
            if (root == _hero)
            {
                var melee = new List<Animator>();
                foreach (var animator in root.GetComponentsInChildren<Animator>(true))
                    foreach (var parameter in animator.parameters)
                        if (parameter.name == "Melee" && parameter.type == AnimatorControllerParameterType.Trigger)
                        { melee.Add(animator); break; }
                _heroMeleeAnimations = melee.ToArray();
                _chainGrip = null;
                foreach (var animator in _heroMeleeAnimations)
                    if (EntryWeaponGrip.TryAttach(animator)) _chainGrip = animator.GetComponent<EntryWeaponGrip>();
                if (_shieldVisual != null) _chainGrip?.FitShield(_shieldVisual);
            }
            RegisterFace(root);
        }

        /// <summary>Project accepted Core displacement into animation and facing; root motion remains disabled.</summary>
        private void AnimateActor(Transform root, long dx, long dz)
        {
            if (!_entryProfile || root == null) return;
            bool moving = dx != 0 || dz != 0;
            if (_actorAnimations.TryGetValue(root, out var animators))
                foreach (var animator in animators)
                    if (animator != null) animator.SetFloat("MoveMagnitude", moving ? 1f : 0f);
            if (moving) root.rotation = Quaternion.LookRotation(new Vector3(dx, 0, dz));
        }

        /// <summary>Track a chapter projection for cleanup and optionally bind reviewed private cosmetic art.</summary>
        private Transform ChapterShape(PrimitiveType primitive, string label, Vector3 position,
            Vector3 scale, Color color, string visualKey = null)
        {
            Transform shape = Shape(primitive, label, position, scale, color);
            _chapterScenery.Add(shape);
            string key = visualKey;
            switch (label)
            {
                case "Cracked Crypt Floor": key = "CryptFloor"; break;
                case "Pillar": key = "CryptPillar"; break;
                case "Pillar capital": key = "CryptPillarCapital"; break;
                case "Crypt Altar": key = "CryptAltar"; break;
                case "Ember_Rift_Ground": key = "EmberFloor"; break;
                case "Ember_Rift_Causeway": key = "EmberCauseway"; break;
                case "Ember_Rift_Boss_Dais": key = "EmberBossDais"; break;
                case "Ember_Rift_Gate": key = "EmberGate"; break;
            }
            if (label.StartsWith("Ember_Rift_Basalt_", StringComparison.Ordinal))
                key = "EmberBasalt";
            if (visualKey != null) FitHungerArt(shape, visualKey);
            else if (key != null) PassiveArtVisuals.TryBind(shape, key);
            return shape;
        }

        /// <summary>Only changes projection. Core collision rules remain canonical and unchanged.</summary>
        private void BuildChapterScenery()
        {
            ResetVillageDetails();
            ResetRavenProjection();
            StartupDiagnostics.Mark(StartupStage.ChapterSceneryStarted);
            BuildChapterSceneryParts();
            StartupDiagnostics.Mark(StartupStage.ChapterSceneryReady);
            StartupDiagnostics.Mark(StartupStage.ExteriorApproachesStarted);
            BuildExteriorApproaches();
            StartupDiagnostics.Mark(StartupStage.ExteriorApproachesReady);
            FinishStreetGrid();
            RefreshRavenCourt();
            PlaceCheckpointLantern(); // issue #320: the Glockenlaterne stands in every area
        }

        private void BuildChapterSceneryParts()
        {
            _worldSkyArea = int.MinValue; // Rebind replacement scenery even at the same saved tick.
            _riftPresentation = null; // the outgoing floor belongs to _chapterScenery
            ClearRegionalWorld();
            foreach (Transform part in _chapterScenery)
                if (part != null && !IsStreetSlab(part)) Destroy(part.gameObject);
            _chapterScenery.Clear();
            _serachFigure = null;
            _memorialGrave = null;
            _woodlandFallbackMaterial=null;
            _woodlandChunks.Clear(); _woodlandPortals.Clear(); _localizedWorldSigns.Clear();
            _campRationVisuals.Clear();
            _worldPassage = null;
            _returnPassage = null;
            _investigationGate = _innerGate = _cryptWarning = _cryptDebris = null;
            ReportNeuroRegion();
            if (_game.InRavenRefuge) { BuildRavenRefugeRoom(); return; }
            if (_game.ChapterId == 2) { BuildArenaScenery(); return; }
            // Inside a village house nothing of the village is shown: the room itself is put up with the village economy.
            if (_game.InsidePlace != VillagePlace.None) { BuildVillageRoomScenery(); return; }
            // Aschenwacht brings its own distant slate ridge; the village's backdrop ring would cut through its walls.
            if (_entryProfile && !_game.InCourt && !_game.InKilnYard && _game.Progression.EntryAct >= 2 && _game.Progression.EntryAct <= 4)
                _chapterScenery.Add(OutdoorBackdrop.Create(_game.Progression.EntryAct));
            if (_game.InJourney) { BuildJourneyScenery(); return; }
            if (_game.InWoodlandRegion) { BuildWoodlandScenery(); return; }
            if (_game.InDungeon) { BuildDungeonScenery(); return; }
            if (_game.Progression.EntryAct == 7) { BuildRattlerDen(); return; }
            if (_game.Progression.EntryAct >= 5) { BuildInvestigationScenery(); return; }
            if (_game.Progression.EntryAct >= 3) { BuildHungerScenery(); if (_game.Progression.EntryAct == 4 && _game.Progression.Woodland.Active) WoodlandPortal("Wald nach Aschenzoll",-20,18); return; }
            if (_game.IsVillage && _game.Progression.EntryAct == 2)
            {
                if (!BuildEntryArt()) BuildEntryVillageFallback();
                float z = ArenaSimulation.ReturnPassageZmm / 1000f;
                float diameter = ArenaSimulation.VillageCourtGateRadiusMm * .002f;
                _returnPassage = ChapterShape(PrimitiveType.Cylinder, "ARE_Return_Passage",
                    new Vector3(0f, GroundHeight(0f, z) + .035f, z),
                    new Vector3(diameter, .02f, diameter), new Color(.45f, .65f, .72f));
                return;
            }
            if (_game.Progression.EntryAct > 0 && BuildEntryArt()) return;
            if (_game.InKilnYard) { BuildKilnFallback(); return; }
            if (_game.InCourt) { BuildCourtFallback(); return; }
            BuildArenaScenery();
        }

        private void BuildArenaScenery()
        {
            bool ember = _game.ChapterId == 2;
            _worldPassage = ChapterShape(PrimitiveType.Cylinder, "ARE_World_Passage",
                new Vector3(ArenaSimulation.PassageXmm / 1000f, 0.02f, ArenaSimulation.PassageZmm / 1000f),
                new Vector3(3.6f, 0.02f, 3.6f), new Color(0.25f, 0.68f, 0.72f));
            _worldPassage.gameObject.SetActive(false);
            if (!ember)
            {
                ChapterShape(PrimitiveType.Cube, "Passage_Arch", new Vector3(0f, 3.2f, 24f),
                    new Vector3(5.2f, 0.55f, 0.65f), new Color(0.27f, 0.29f, 0.30f));
                foreach (int side in new[] { -1, 1 })
                    ChapterShape(PrimitiveType.Cube, "Passage_Stone", new Vector3(side * 2.6f, 1.5f, 24f),
                        new Vector3(0.65f, 3f, 0.65f), new Color(0.27f, 0.29f, 0.30f));
            }
            if (_game.IsVillage) ChapterShape(PrimitiveType.Cube, "ARE_Camp_Supply", new Vector3(ArenaSimulation.CampXmm / 1000f, 0.4f, ArenaSimulation.CampZmm / 1000f),
                new Vector3(1.1f, 0.8f, 0.8f), new Color(0.44f, 0.31f, 0.18f));
            if (_game.IsVillage)
            {
                ChapterShape(PrimitiveType.Cube, "ARE_Outpost_Platform", new Vector3(-5f, -0.08f, -6f),
                    new Vector3(8f, 0.12f, 6f), new Color(0.30f, 0.26f, 0.20f));
                foreach (int side in new[] { -1, 1 })
                    ChapterShape(PrimitiveType.Cube, "ARE_Outpost_Post", new Vector3(-5f + side * 3f, 1.5f, -8.5f),
                        new Vector3(0.3f, 3f, 0.3f), new Color(0.32f, 0.24f, 0.17f));
                ChapterShape(PrimitiveType.Cube, "ARE_Outpost_Canopy", new Vector3(-5f, 3f, -8.5f),
                    new Vector3(7f, 0.14f, 2f), new Color(0.34f, 0.43f, 0.38f));
            }
            RenderSettings.ambientLight = ember ? new Color(0.45f, 0.20f, 0.14f) :
                new Color(0.27f, 0.30f, 0.39f);
            RenderSettings.fogColor = ember ? new Color(0.21f, 0.07f, 0.055f) :
                new Color(0.055f, 0.067f, 0.09f);
            RenderSettings.fogDensity = ember ? 0.022f : 0.014f;

            if (!ember)
            {
                // Above the ossuary the floor ends at the crypt's south wall (z -27 m), where the first stair goes down.
                bool ossuary = OssuaryBelowCrypt;
                ChapterShape(PrimitiveType.Cube, "Cracked Crypt Floor", new Vector3(0f, -0.42f, ossuary ? 0.75f : 0f),
                    new Vector3(57f, 0.6f, ossuary ? 55.5f : 57f), new Color(0.16f, 0.18f, 0.20f));
                if (ossuary) BuildOssuaryFallback();
                for (int x = -24; x <= 24; x += 8)
                    ChapterShape(PrimitiveType.Cube, "Stone inlay", new Vector3(x, -0.105f, 0f),
                        new Vector3(0.13f, 0.025f, 54f), new Color(0.24f, 0.26f, 0.28f));
                for (int z = -24; z <= 24; z += 8)
                    ChapterShape(PrimitiveType.Cube, "Stone inlay", new Vector3(0f, -0.103f, z),
                        new Vector3(54f, 0.025f, 0.13f), new Color(0.24f, 0.26f, 0.28f));
                foreach (int x in new[] { -7, 7 })
                    foreach (int z in new[] { -7, 7 })
                    {
                        ChapterShape(PrimitiveType.Cylinder, "Pillar", new Vector3(x, 2.2f, z),
                            new Vector3(2.2f, 2.2f, 2.2f), new Color(0.25f, 0.25f, 0.28f));
                        ChapterShape(PrimitiveType.Cylinder, "Pillar capital", new Vector3(x, 4.48f, z),
                            new Vector3(2.7f, 0.23f, 2.7f), new Color(0.36f, 0.34f, 0.33f));
                    }
                ChapterShape(PrimitiveType.Cylinder, "Crypt Altar", new Vector3(0f, 0.65f, 12.8f),
                    new Vector3(3f, 0.7f, 3f), new Color(0.31f, 0.18f, 0.18f));
                if (_game.IsVillage)
                {
                    BuildAschengrenzeScenery();
                    ApplyAschengrenzeArt();
                }
                return;
            }

            // Chapter II: glowing fracture lines, obsidian columns, ruined gate and boss dais.
            ChapterShape(PrimitiveType.Cube, "Ember_Rift_Ground", new Vector3(0f, -0.42f, 0f),
                new Vector3(57f, 0.6f, 57f), new Color(0.12f, 0.105f, 0.115f));
            ChapterShape(PrimitiveType.Cube, "Ember_Rift_Causeway", new Vector3(0f, -0.1f, 0f),
                new Vector3(10f, 0.12f, 52f), new Color(0.26f, 0.19f, 0.17f));
            for (int i = -3; i <= 3; i++)
            {
                ChapterShape(PrimitiveType.Cube, "Ember_Rift_Fissure_" + i,
                    new Vector3(i * 7.3f, -0.09f, 17f - (i % 2) * 9f),
                    new Vector3(0.24f, 0.055f, 13f), new Color(0.98f, 0.20f, 0.07f));
            }
            foreach (int x in new[] { -7, 7 })
                foreach (int z in new[] { -7, 7 })
                {
                    ChapterShape(PrimitiveType.Cylinder, "Ember_Rift_Basalt_" + x + "_" + z,
                        new Vector3(x, 2.5f, z), new Vector3(2.25f, 2.6f, 2.25f),
                        new Color(0.19f, 0.17f, 0.19f));
                    ChapterShape(PrimitiveType.Cube, "Ember_Rift_Glow_" + x + "_" + z,
                        new Vector3(x, 4.8f, z), new Vector3(1.9f, 0.22f, 1.9f),
                        new Color(1f, 0.31f, 0.09f));
                }
            ChapterShape(PrimitiveType.Cylinder, "Ember_Rift_Boss_Dais",
                new Vector3(0f, DaisCenterHeight, DaisZ), new Vector3(2f * DaisRadius, DaisHalfHeight, 2f * DaisRadius),
                new Color(0.38f, 0.15f, 0.13f));
            ChapterShape(PrimitiveType.Cube, "Ember_Rift_Gate",
                new Vector3(0f, 3.2f, 24f), new Vector3(7f, 0.8f, 0.9f),
                new Color(0.24f, 0.20f, 0.19f));
            ChapterShape(PrimitiveType.Cube, "Ember_Rift_Gate_Left",
                new Vector3(-3.5f, 1.4f, 24f), new Vector3(0.85f, 3.6f, 0.85f),
                new Color(0.24f, 0.20f, 0.19f));
            ChapterShape(PrimitiveType.Cube, "Ember_Rift_Gate_Right",
                new Vector3(3.5f, 1.4f, 24f), new Vector3(0.85f, 3.6f, 0.85f),
                new Color(0.24f, 0.20f, 0.19f));
            BuildEmberRiftRim();
            if (_game.RiftFloor > 0)
            {
                _riftPresentation = RiftPresentation.Build(_game.RiftFloor, EmberSurfaceHeight, Material);
                _chapterScenery.Add(_riftPresentation.transform);
            }
        }

        // The authored cylinder uses unit radius .5 and extends one unit above its centre.
        private static float EmberSurfaceHeight(float x, float z)
        {
            float dz = z - DaisZ;
            if (x * x + dz * dz <= DaisRadius * DaisRadius) return DaisCenterHeight + DaisHalfHeight;
            return Mathf.Abs(x) <= 5f && Mathf.Abs(z) <= 26f ? -.04f : -.12f;
        }

        private void ProjectBossWarning(MonsterState warden)
        {
            if (warden == null)
            {
                if (_bossWarning != null && _bossWarning.gameObject.activeSelf) _bossWarning.gameObject.SetActive(false);
                return;
            }
            const int segments = 64;
            if (_bossWarning == null)
            {
                _bossWarning = new GameObject("Ember_Warden_Telegraph").AddComponent<LineRenderer>();
                _bossWarning.loop = true;
                _bossWarning.positionCount = segments;
                _bossWarning.widthMultiplier = .18f;
                _bossWarning.generateLightingData = true;
                _bossWarning.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _bossWarning.receiveShadows = false;
                _bossWarningMaterial = Material(new Color(1f, .52f, .12f));
                if (_bossWarningMaterial.HasProperty("_EmissionColor"))
                {
                    _bossWarningMaterial.EnableKeyword("_EMISSION");
                    _bossWarningMaterial.SetColor("_EmissionColor", new Color(1f, .25f, .035f));
                }
                _bossWarning.sharedMaterial = _bossWarningMaterial;
                _bossWarning.useWorldSpace = false;
                _bossWarning.gameObject.SetActive(false);
            }
            Vector3 center = new Vector3(warden.Xmm * .001f, 0f, warden.Zmm * .001f);
            if (_bossWarning.gameObject.activeSelf && _bossWarning.transform.position == center) return;
            _bossWarning.transform.position = center;
            float radius = ArenaSimulation.EmberPulseRadiusMm * .001f;
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                float x = radius * Mathf.Cos(angle), z = radius * Mathf.Sin(angle);
                _bossWarning.SetPosition(i, new Vector3(x, EmberSurfaceHeight(center.x + x, center.z + z) + .12f, z));
            }
            _bossWarning.gameObject.SetActive(true);
        }

        private void ClearBossWarning()
        {
            if (_bossWarning != null) Destroy(_bossWarning.gameObject);
            if (_bossWarningMaterial != null) Destroy(_bossWarningMaterial);
            _bossWarning = null;
            _bossWarningMaterial = null;
        }

        /// <summary>
        /// Die Aschengrenze, first arrival. Projection-only scenery; core positions,
        /// NPC behavior, interaction, passage and save authority are never modified.
        /// All pieces are registered through ChapterShape for cleanup on zone transfer.
        /// </summary>
        private void BuildAschengrenzeScenery()
        {
            Color ashstone = new Color(0.26f, 0.25f, 0.26f);
            Color iron = new Color(0.20f, 0.21f, 0.23f);
            Color timber = new Color(0.30f, 0.19f, 0.14f);
            Color roof = new Color(0.37f, 0.22f, 0.19f);
            Color pavement = new Color(0.36f, 0.31f, 0.26f);

            // The road follows the established camp and north passage anchors.
            // No mesh/collider is permitted to decide navigation or combat here.
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Approach_Road",
                new Vector3(-2.5f, -0.085f, -7.7f), new Vector3(3.2f, 0.055f, 17f), pavement);
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_North_Road",
                new Vector3(0f, -0.083f, 11f), new Vector3(2.8f, 0.06f, 25f), pavement);
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Market_Square",
                new Vector3(-6.8f, -0.067f, -10.5f), new Vector3(8f, 0.09f, 7f), ashstone);
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Supply_Hall",
                new Vector3(-12.5f, 1.4f, -8.7f), new Vector3(5.4f, 2.8f, 5f), timber);
            // An unfilled shelf illustrates the canonical missing stock (8/10 on new saves).
            // It is not evidence that any particular person committed a theft.
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Missing_Rations",
                new Vector3(-9.2f, 0.34f, -11.1f), new Vector3(1.8f, 0.25f, 0.65f), ashstone);
            for (int occupied = 0; occupied < SocialLedger.CampCapacity; occupied++)
            {
                int column = occupied % 5;
                int row = occupied / 5;
                Transform ration = ChapterShape(PrimitiveType.Cube,
                    "Aschengrenze_Stored_Ration_" + occupied,
                    new Vector3(-9.85f + column * 0.32f, 0.61f, -11.32f + row * 0.46f),
                    new Vector3(0.23f, 0.28f, 0.28f), timber);
                ration.gameObject.SetActive(occupied < _game.Progression.Social.CampProvisions);
                _campRationVisuals.Add(ration);
            }
            Transform leftRoof = ChapterShape(PrimitiveType.Cube, "Aschengrenze_Hall_Roof_Left",
                new Vector3(-13.95f, 3.15f, -8.7f), new Vector3(3.4f, 0.22f, 5.8f), roof);
            leftRoof.rotation = Quaternion.Euler(0f, 0f, 22f);
            Transform rightRoof = ChapterShape(PrimitiveType.Cube, "Aschengrenze_Hall_Roof_Right",
                new Vector3(-11.05f, 3.15f, -8.7f), new Vector3(3.4f, 0.22f, 5.8f), roof);
            rightRoof.rotation = Quaternion.Euler(0f, 0f, -22f);
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Hall_Door",
                new Vector3(-9.76f, 0.9f, -8.7f), new Vector3(0.13f, 1.8f, 1.35f), iron);

            // The original supplier's camp is beside the building, not replaced.
            for (int index = 0; index < 3; index++)
                ChapterShape(PrimitiveType.Cube, "Aschengrenze_Provision_Crate_" + index,
                    new Vector3(-7.4f + index * 0.85f, 0.37f, -7.3f),
                    new Vector3(0.72f, 0.74f, 0.72f), timber);
            ChapterShape(PrimitiveType.Cylinder, "Aschengrenze_Stone_Well",
                new Vector3(-5.8f, 0.55f, -12.4f), new Vector3(1.35f, 0.65f, 1.35f), ashstone);
            for (int stall = 0; stall < 2; stall++)
            {
                float x = -9.2f + 5.1f * stall;
                ChapterShape(PrimitiveType.Cube, "Aschengrenze_Market_Counter_" + stall,
                    new Vector3(x, 0.82f, -13f), new Vector3(2.7f, 0.9f, 0.9f), timber);
                ChapterShape(PrimitiveType.Cube, "Aschengrenze_Market_Canopy_" + stall,
                    new Vector3(x, 2.38f, -13f), new Vector3(3.2f, 0.22f, 2f),
                    stall == 0 ? roof : new Color(0.32f, 0.36f, 0.28f));
                for (int side = -1; side <= 1; side += 2)
                    ChapterShape(PrimitiveType.Cube,
                        "Aschengrenze_Market_Post_" + stall + "_" + side,
                        new Vector3(x + 1.3f * side, 1.1f, -13.6f),
                        new Vector3(0.17f, 2.2f, 0.17f), timber);
            }

            // The watch is a visible warning at the edge of the settled area.
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Watchtower",
                new Vector3(-14.5f, 3.8f, -1.8f), new Vector3(4.1f, 0.45f, 4.1f), timber);
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                    ChapterShape(PrimitiveType.Cube,
                        "Aschengrenze_Watch_Post_" + dx + "_" + dz,
                        new Vector3(-14.5f + 1.7f * dx, 1.8f, -1.8f + 1.7f * dz),
                        new Vector3(0.38f, 3.6f, 0.38f), timber);
            ChapterShape(PrimitiveType.Cylinder, "Aschengrenze_Signal_Beacon",
                new Vector3(-14.5f, 4.55f, -1.8f), new Vector3(0.9f, 0.5f, 0.9f),
                new Color(0.95f, 0.45f, 0.17f));
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Watch_Fence_West",
                new Vector3(-18.5f, 1.05f, 1.2f), new Vector3(6f, 2.1f, 0.33f), iron);
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_Watch_Fence_East",
                new Vector3(11.0f, 1.05f, 1.2f), new Vector3(10f, 2.1f, 0.33f), iron);

            // Existing Passage_Arch at Z=24 stays the sole real travel portal.
            foreach (int side in new[] { -1, 1 })
            {
                ChapterShape(PrimitiveType.Cube, "Aschengrenze_North_Banner_" + side,
                    new Vector3(side * 4.1f, 2.5f, 21.3f),
                    new Vector3(0.55f, 2.1f, 0.10f),
                    new Color(0.53f, 0.23f, 0.16f));
                ChapterShape(PrimitiveType.Cylinder, "Aschengrenze_North_Stone_" + side,
                    new Vector3(side * 4.1f, 0.55f, 20.6f),
                    new Vector3(1.05f, 0.55f, 1.05f), ashstone);
            }
        }

        /// <summary>
        /// Replaces blockout landmarks with reviewed passive village meshes when the private
        /// overlay is installed. Without it the complete primitive fallback stays visible.
        /// Presentation only: nothing here is read by the Core.
        /// </summary>
        private void ApplyAschengrenzeArt()
        {
            _chapterScenery.Add(new GameObject(AschengrenzeArt.BackdropLabel).transform);
            var bound = new HashSet<string>();
            foreach (Transform shape in _chapterScenery)
            {
                string key = AschengrenzeArt.KeyFor(shape.name);
                if (key != null && PassiveArtVisuals.TryBindGrounded(shape, key, AschengrenzeArt.GroundY))
                    bound.Add(shape.name);
            }
            foreach (Transform shape in _chapterScenery)
            {
                string owner = AschengrenzeArt.OwnerOf(shape.name);
                if (owner == null || !bound.Contains(owner)) continue;
                Renderer renderer = shape.GetComponent<Renderer>();
                if (renderer != null) renderer.enabled = false;
            }
        }

        // The crypt landing includes the last shallow step at z = -34.26 m.
        // Its paving was authored above the walk surface. Seat the existing
        // pieces once, before the court is projected into the exterior frame.
        private static void SeatCryptLanding(Transform art)
        {
            if (art == null) return;
            foreach (Transform group in art)
            {
                bool paving = group.name == "Prozessionsweg";
                bool steps = group.name == "Treppenabstieg";
                bool edging = group.name == "Wegsaum";
                if (!paving && !steps && !edging) continue;
                foreach (Transform holder in group)
                {
                    Vector3 p = holder.position;
                    if (p.z >= -34f || holder.childCount != 1 || holder.GetChild(0).name != holder.name) continue;
                    if (paving && !holder.name.StartsWith("Gehwegplatte_", StringComparison.Ordinal)) continue;
                    if (steps && holder.name != "Flachstufe" || edging && holder.name != "Friesplatte") continue;
                    var piece = holder.GetComponentInChildren<MeshRenderer>();
                    if (piece == null) continue;
                    float surface = CourtLayout.HeightMm(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.z * 1000f)) * .001f;
                    float excess = piece.bounds.max.y - surface;
                    // Correct only the measured excess of up to two height-grid increments.
                    if (excess > 0f && excess <= 2 * CourtLayout.HeightStepMm * .001f)
                        holder.position = p - Vector3.up * excess;
                }
            }
        }

        /// <summary>Install privately composed real meshes; the Core still owns all walkability and resources.</summary>
        private bool BuildEntryArt()
        {
            string key = _game.IsVillage ? "EntryVillageWorld" : _game.InKilnYard ? "EntryKilnWorld" : _game.InCourt ? "EntryCourtWorld" : "EntryCryptWorld";
            bool fixedVillage = _game.IsVillage && OpenWorldPilotRuntimeEnabled && _entryProfile;
            GameObject root;
            if (fixedVillage)
            {
                if (_gateBuildings == null) LoadGateVillage(Resources.Load<GameObject>("ARE/Visuals/EntryVillageWorld"));
                if (_gateVillage == null) return false;
                root = _gateVillage.gameObject;
            }
            else
            {
                root = new GameObject(_game.IsVillage ? AschengrenzeArt.BackdropLabel : _game.InKilnYard ? "AshenCrypt_KilnYard" :
                    _game.InCourt ? "AshenCrypt_BellCourt" : "AshenCrypt_Architecture");
                if (!PassiveArtVisuals.TryBind(root.transform, key)) { Destroy(root); return false; }
                if (_game.InCourt) SeatCryptLanding(root.transform.Find("Art_EntryCourtWorld"));
                _chapterScenery.Add(root.transform);
            }
            // The court art's own far backdrop (Horizonterweiterung/Fernkulisse, added 2026-12-06) slopes into the graves beside
            // the way to the village (issue #301, the "mountain" of the Play 1.0.3 stream). The Weltferne plate gives the horizon.
            if (_game.InCourt) { var far = root.transform.Find("Art_EntryCourtWorld/Horizonterweiterung/Fernkulisse"); if (far != null) far.gameObject.SetActive(false); }
            if (_game.InCourt) { PlaceSerach(root.transform); BuildChildChapel(root.transform); BuildSerachEmbers(root.transform); BuildMemorialGrave(root.transform); AddCourtFireLights(root.transform); AddCourtAshPlain(root.transform); AddKilnSideGate(root.transform); }
            // Court art authored before the Totenhain: its walkable ground west of the gate still needs something to stand on.
            if (_game.InCourt && root.transform.Find("Art_EntryCourtWorld/Westlicher Totenhain") == null) BuildTotenhainFallback();
            // Crypt art authored before the ossuary: open its south wall at the stair as the builder does and put the nave
            // pillars, the stairs and both halls up in primitives.
            if (key == "EntryCryptWorld" && OssuaryBelowCrypt && root.transform.Find("Art_EntryCryptWorld/" + OssuaryArtGroup) == null)
            {
                foreach (Transform part in root.GetComponentsInChildren<Transform>())
                    if (part.name == "South vault wall" && Mathf.Abs(part.position.x) < 5f) part.gameObject.SetActive(false);
                BuildOssuaryFallback();
            }
            if (_game.InKilnYard)
            {
                AddCourtAshPlain(root.transform);
                if (OpenWorldPilotRuntimeEnabled && !OpenWorldPilotKilnSupports.TryBind(root.transform))
                    Debug.LogWarning("Pilot fitted kiln supports unavailable; original art preserved.");
                AddKilnYard(root.transform);
            }
            if (_game.IsVillage && !fixedVillage)
            {
                var floor = root.transform.Find("Art_EntryVillageWorld/Ground");
                if (floor != null) WorldSurfacePresentation.DressVillageSoil(floor.GetComponent<MeshRenderer>());
                CollectWalkSurfaces(root.transform);
                MarketGoodsPresentation.Dress(root.transform);
            }
            else _walkSurfaces.Clear();
            var passage = new GameObject("ARE_World_Passage");
            passage.transform.position = _game.InKilnYard
                ? new Vector3(KilnLayout.ExitXmm / 1000f, 1.5f + KilnLayout.HeightMm(KilnLayout.ExitXmm, KilnLayout.ExitZmm) / 1000f, KilnLayout.ExitZmm / 1000f)
                : _game.InCourt ? new Vector3(CourtLayout.ExitXmm / 1000f,
                    1.5f + CourtLayout.HeightMm(CourtLayout.ExitXmm, CourtLayout.ExitZmm) / 1000f, CourtLayout.ExitZmm / 1000f) : new Vector3(0f, 1.5f, 24f);
            var light = passage.AddComponent<Light>();
            light.type = LightType.Point; light.range = 6f; light.intensity = 2.5f;
            light.color = new Color(1f, 0.64f, 0.3f);
            _worldPassage = passage.transform;
            _chapterScenery.Add(_worldPassage);
            passage.SetActive(false);
            RenderSettings.ambientLight = _game.IsVillage || _game.InCourt || _game.InKilnYard ? new Color(0.47f, 0.48f, 0.5f) : new Color(0.26f, 0.30f, 0.36f);
            RenderSettings.fogColor = _game.IsVillage ? new Color(0.24f, 0.28f, 0.29f) : new Color(0.045f, 0.055f, 0.07f);
            RenderSettings.fogDensity = _game.IsVillage ? 0.007f : 0.012f;
            if (key == "EntryCryptWorld")
            {
                // Reflected slate light keeps the ribs and the stair edges legible below the roof. The crypt is an interior
                // under Dauernacht: RefreshWorldSky re-applies only the sun and the flat probe, which it takes from this ambient.
                RenderSettings.ambientLight = new Color(.59f,.61f,.65f);
                ApplyFlatWorldSkyProbe();
                foreach (float z in new[]{-121f,-104f,-73f,-53f,-35f,0f,17f})
                {
                    var niche = new GameObject("Ossuary architectural light");
                    niche.transform.SetParent(root.transform, false);
                    niche.transform.localPosition = new Vector3(z < -40f ? 5f : -3f, 4f + ArenaSimulation.OssuaryHeightMm((long)(z*1000))*.001f, z);
                    var lamp=niche.AddComponent<Light>();
                    lamp.type=LightType.Point; lamp.range=23f; lamp.intensity=7f; lamp.shadows=LightShadows.None;
                    lamp.color=z < -90f ? new Color(.40f,.69f,1f) : new Color(1f,.52f,.22f);
                }
            }
            if (!_game.IsVillage && !_game.InKilnYard)
                foreach (int x in new[] { -7, 7 })
                    foreach (int z in new[] { -7, 7 })
                    {
                        var ember = new GameObject("Vault ember light");
                        ember.transform.position = new Vector3(x, 2.5f, z);
                        var glow = ember.AddComponent<Light>();
                        glow.type = LightType.Point; glow.color = new Color(1f, .52f, .19f);
                        glow.range = 11f; glow.intensity = 3.2f;
                        _chapterScenery.Add(ember.transform);
                    }
            if (_game.IsVillage)
            {
                for (int i = 0; i < SocialLedger.CampCapacity; i++)
                    CreateEntryRation(i, "EntryRation");
            }
            return true;
        }

        /// <summary>Visible development-only geometry follows every Core footprint; it is not finished world art.</summary>
        /// <summary>Without the private sets: a plain floor under Aschenwacht's walkable area and the passage at the tower door.</summary>
        private void BuildCourtFallback()
        {
            var serachSite = new GameObject("Aschenwacht_SerachSite").transform;
            _chapterScenery.Add(serachSite);
            PlaceSerach(serachSite);
            BuildChildChapel(serachSite);
            BuildSerachEmbers(serachSite);
            BuildMemorialGrave(serachSite);
            ChapterShape(PrimitiveType.Cube, "Aschenwacht_FallbackFloor", new Vector3(0f, -.05f, 12f), new Vector3(86f, .1f, 120f), new Color(.30f, .30f, .32f));
            _worldPassage = ChapterShape(PrimitiveType.Cylinder, "ARE_World_Passage",
                new Vector3(CourtLayout.ExitXmm / 1000f, .03f, CourtLayout.ExitZmm / 1000f), new Vector3(3.6f, .02f, 3.6f), new Color(.25f, .68f, .72f));
            _worldPassage.gameObject.SetActive(false);
            RenderSettings.ambientLight = new Color(0.47f, 0.48f, 0.5f);
            BuildTotenhainFallback();
        }

        /// <summary>The group OssuaryAuthoring.Build adds to the crypt art; crypt art without it was built before the ossuary.</summary>
        private const string OssuaryArtGroup = "Aschenwacht - Schiff der Wachenden";

        /// <summary>Where the Core opens the ossuary under the start crypt (ArenaSimulation.OssuaryCanStand).</summary>
        private bool OssuaryBelowCrypt => _game.ChapterId == 1 && _game.Progression.EntryAct == 1 && !_game.InDungeon && !_game.InCourt && !_game.InKilnYard;

        /// <summary>
        /// Without the ossuary art: the six nave pillars the Core blocks, both stairs as ramps on the Core's heights (8 m wide,
        /// as the art's steps) and the two halls with their floors, twelve pillars and end walls where OssuaryAuthoring.Hall
        /// stands them. Built once with the chapter scenery and destroyed with it.
        /// </summary>
        private void BuildOssuaryFallback()
        {
            var stone = new Color(.25f, .25f, .28f);
            var floor = new Color(.19f, .20f, .22f);
            foreach (int side in new[] { -1, 1 })
                foreach (int z in new[] { -14, 0, 14 })
                    ChapterShape(PrimitiveType.Cube, "Ossuary_FallbackNavePillar", new Vector3(side * 15.5f, 4.5f, z), new Vector3(2.1f, 9f, 2.1f), stone);
            // Each stair falls 6 m over 18 m: a slab whose top runs from the upper landing to the hall floor below.
            float slope = Mathf.Atan2(6f, 18f);
            foreach (int start in new[] { -27, -81 })
            {
                float top = ArenaSimulation.OssuaryHeightMm(start * 1000L) / 1000f;
                var ramp = ChapterShape(PrimitiveType.Cube, "Ossuary_FallbackStair",
                    new Vector3(0f, top - 3f - .15f * Mathf.Cos(slope), start - 9f + .15f * Mathf.Sin(slope)),
                    new Vector3(8f, .3f, Mathf.Sqrt(18f * 18f + 6f * 6f)), floor);
                ramp.rotation = Quaternion.Euler(-slope * Mathf.Rad2Deg, 0f, 0f);
            }
            // The halls: north wall z, length, width and the |x| where the end walls stop at the side walls.
            foreach (var hall in new[] { new[] { -45f, 36f, 34f }, new[] { -99f, 39f, 42f } })
            {
                float north = hall[0], length = hall[1], width = hall[2];
                float y = ArenaSimulation.OssuaryHeightMm((long)(north * 1000f) - 1000L) / 1000f;
                ChapterShape(PrimitiveType.Cube, "Ossuary_FallbackHallFloor", new Vector3(0f, y - .05f, north - length / 2f), new Vector3(width, .1f, length), floor);
                foreach (int side in new[] { -1, 1 })
                {
                    foreach (float k in new[] { 7f, 19f, 31f })
                        ChapterShape(PrimitiveType.Cube, "Ossuary_FallbackHallPillar", new Vector3(side * 10.5f, y + 4f, north - k), new Vector3(2.7f, 8f, 2.7f), stone);
                    foreach (float edge in new[] { 0f, length })
                        ChapterShape(PrimitiveType.Cube, "Ossuary_FallbackEndWall", new Vector3(side * (width + 8f) / 4f, y + 4f, north - edge),
                            new Vector3((width - 8f) / 2f, 8f, 1f), stone);
                }
            }
        }

        private static Mesh _totenhainFallbackMesh;

        /// <summary>
        /// Without the private Totenhain art: its 84 by 92 m ground, and a low dark block over every 0.5 m cell of the garden
        /// that the Core keeps the wanderer out of (grave groups, burial beds, shrine, ash trees, walls), read from
        /// <see cref="CourtLayout"/> itself, so the markers follow the public footprints the layout was generated from.
        /// </summary>
        private void BuildTotenhainFallback()
        {
            // x -126..-43 m, a centimetre below the court floor so the two never flicker where they meet at the gate.
            ChapterShape(PrimitiveType.Cube, "Totenhain_FallbackFloor", new Vector3(-84.5f, -.06f, 0f), new Vector3(83f, .1f, 92f), new Color(.27f, .27f, .28f));
            if (_totenhainFallbackMesh == null) _totenhainFallbackMesh = TotenhainFallbackMesh();
            var graves = new GameObject("Totenhain_FallbackGraves");
            graves.AddComponent<MeshFilter>().sharedMesh = _totenhainFallbackMesh;
            graves.AddComponent<MeshRenderer>().sharedMaterial = Material(new Color(.16f, .16f, .18f));
            _chapterScenery.Add(graves.transform);
        }

        // The memorial's stand-in stone and flower stay visible: no fallback block is laid over their ground.
        private static bool TotenhainFallbackBlocked(long x, long z) => !CourtLayout.CanStand(x, z) && !MemorialFootprint(x, z);

        private static Mesh TotenhainFallbackMesh()
        {
            const long Step = 500L, West = -125000L, East = -42500L;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (long z = -45000L; z < 45000L; z += Step)
                for (long x = West; x < East; x += Step)
                {
                    if (!TotenhainFallbackBlocked(x + Step / 2, z + Step / 2)) continue;
                    long end = x; // one block per blocked run along the row
                    while (end + Step < East && TotenhainFallbackBlocked(end + Step + Step / 2, z + Step / 2)) end += Step;
                    AddFallbackBlock(vertices, triangles, x * .001f, (end + Step) * .001f, z * .001f, (z + Step) * .001f, .6f);
                    x = end;
                }
            var mesh = new Mesh { name = "Totenhain_FallbackGraves" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Top and four sides, each face with its own corners (clockwise seen from outside) so it stays flat-shaded.</summary>
        private static void AddFallbackBlock(List<Vector3> v, List<int> t, float x0, float x1, float z0, float z1, float top)
        {
            FallbackQuad(v, t, new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x1, top, z1), new Vector3(x1, top, z0));
            FallbackQuad(v, t, new Vector3(x0, 0f, z0), new Vector3(x0, top, z0), new Vector3(x1, top, z0), new Vector3(x1, 0f, z0));
            FallbackQuad(v, t, new Vector3(x1, 0f, z1), new Vector3(x1, top, z1), new Vector3(x0, top, z1), new Vector3(x0, 0f, z1));
            FallbackQuad(v, t, new Vector3(x0, 0f, z1), new Vector3(x0, top, z1), new Vector3(x0, top, z0), new Vector3(x0, 0f, z0));
            FallbackQuad(v, t, new Vector3(x1, 0f, z0), new Vector3(x1, top, z0), new Vector3(x1, top, z1), new Vector3(x1, 0f, z1));
        }

        private static void FallbackQuad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        private void BuildEntryVillageFallback()
        {
            ChapterShape(PrimitiveType.Cube, "Aschengrenze_FallbackSoil", new Vector3(0f, -.05f, 0f),
                new Vector3(60f, .1f, 60f), new Color(.36f, .31f, .26f));
            _worldPassage = ChapterShape(PrimitiveType.Cylinder, "ARE_World_Passage", new Vector3(0, .03f, 24),
                new Vector3(3.6f, .02f, 3.6f), new Color(.25f, .68f, .72f));
            for (int i = 0; i < EntryWorldLayout.BuildingCount; i++)
            {
                var b = EntryWorldLayout.Building(i);
                ChapterShape(PrimitiveType.Cube, "Entry_Footprint_" + b.Id,
                    new Vector3(b.X / 1000f, 1.5f, b.Z / 1000f),
                    new Vector3(b.HalfWidth * 2 / 1000f, 3f, b.HalfDepth * 2 / 1000f), new Color(.42f, .36f, .29f));
            }
            for (int i = 0; i < SocialLedger.CampCapacity; i++) CreateEntryRation(i, "EntryRation");
        }

        /// <summary>Keep real stock visible if its optional private mesh is absent; the Core owns the count.</summary>
        private Transform CreateEntryRation(int index, string visualKey)
        {
            var ration = ChapterShape(PrimitiveType.Cube, "Aschengrenze_Stored_Ration_" + index,
                new Vector3(ArenaSimulation.CampXmm / 1000f + 1.05f + index % 5 * .32f,
                    .50f, ArenaSimulation.CampZmm / 1000f + .28f + index / 5 * .46f),
                Vector3.one, new Color(.44f, .31f, .18f));
            if (!PassiveArtVisuals.TryBind(ration, visualKey)) ration.localScale = new Vector3(.23f, .28f, .28f);
            ration.gameObject.SetActive(index < _game.Progression.Social.CampProvisions);
            _campRationVisuals.Add(ration);
            return ration;
        }

        /// <summary>Build a visual for one existing Core monster and register its movement animator.</summary>
        private void SpawnMonster(MonsterState monster)
        {
            if (monster.Rift != RiftFoe.None && _riftPresentation != null)
            {
                var actor = _riftPresentation.Spawn(monster);
                _monsterVisuals.Add(monster.Id, actor);
                RegisterActorMotion(actor);
                _combatProjectedActors[monster.Id] = monster;
                return;
            }
            if (monster.Kind == 4 || monster.Kind == 5) return;
            PrimitiveType primitive = monster.Kind >= 2 ? PrimitiveType.Capsule : PrimitiveType.Sphere;
            Vector3 scale = monster.Kind >= 2 ? new Vector3(2.5f, 2.1f, 2.5f) :
                (monster.Kind == 1 ? new Vector3(1.8f, 1.8f, 1.8f) : Vector3.one * 1.45f);
            Color color = monster.Kind == 3 ? new Color(0.95f, 0.33f, 0.14f) :
                (monster.Kind == 2 ? new Color(0.55f, 0.13f, 0.14f) :
                (monster.Kind == 1 ? new Color(0.50f, 0.39f, 0.18f) : new Color(0.35f, 0.65f, 0.32f)));
            Transform root = Shape(primitive, "Enemy_" + monster.Id,
                new Vector3(monster.Xmm / 1000f, scale.y * 0.6f, monster.Zmm / 1000f), scale, color);
            _monsterVisuals.Add(monster.Id, root);
            // Only a named crypt actor owns the generic rig. Unnamed monsters of the same
            // combat role keep their original bodies and equipment, including in older saves.
            string reaver = _entryProfile && _game.InDungeon
                ? monster.DefinitionId switch
                {
                    MonsterCatalog.GravebornRavager => "GravebornRavager",
                    MonsterCatalog.SkullhornReaver => "SkullhornReaver",
                    MonsterCatalog.DreadclawWarlord => "DreadclawWarlord",
                    _ => null
                } : null;
            if (reaver == null || !PassiveArtVisuals.TryBindGrounded(root, reaver, 0f))
            {
                if (_game.InImmergruen && monster.Id >= ArenaSimulation.CityGuardFirstId && monster.Id < ArenaSimulation.CityGuardFirstId + ArenaSimulation.CityGuardCount &&
                    (PassiveArtVisuals.TryBindGrounded(root, "ImmergruenGuard", 0f) ||   // the owner's knight (10 December 2026)
                     PassiveArtVisuals.TryBindGrounded(root, monster.Id % 2 == 0 ? "Guard1" : "Guard0", 0f))) { }   // the city watch (Torschluss)
                else if (!_entryProfile || !PassiveArtVisuals.TryBindGrounded(root, "EntryEnemy" + monster.Kind, 0f))
                    PassiveArtVisuals.TryBind(root, "Enemy" + monster.Kind);
                BindRoleArt(root, monster.Role);
            }
            RegisterActorMotion(root);
            // The blockout crown marks the earlier stand-in only; a figure with clips of its own is the Ember Warden already.
            if (monster.Kind == 3 && EnemyClipsOf(monster.Id, root).Controllers.Length == 0)
            {
                Transform crown = Shape(PrimitiveType.Cylinder, "Ember_Warden_Crown",
                    Vector3.zero, new Vector3(1.3f, 0.12f, 1.3f),
                    new Color(1f, 0.68f, 0.2f));
                crown.SetParent(root, false);
                crown.localPosition = new Vector3(0f, 0.75f, 0f);
            }
            _combatProjectedActors[monster.Id] = monster;
        }

        /// <summary>Read the current physical viewport once per input or drawing pass.</summary>
        /// <summary>
        /// Presentation test hook: when set, HUD/menu geometry uses this full-screen size instead of the
        /// device screen (for deterministic phone/tablet captures in batch runs). Never affects gameplay.
        /// </summary>
        public static Vector2? HudScreenOverride;
        private static float HudScreenWidth { get { return HudScreenOverride.HasValue ? HudScreenOverride.Value.x : Screen.width; } }
        private static float HudScreenHeight { get { return HudScreenOverride.HasValue ? HudScreenOverride.Value.y : Screen.height; } }

        private ArenaHudLayout CurrentHudLayout()
        {
            Vector2? s = HudScreenOverride;
            bool ring = _game != null && _game.CombatV2, heal = ring && _game.Progression.Healing.Learned;
            return s.HasValue ? new ArenaHudLayout(s.Value.x, s.Value.y, new Rect(0f, 0f, s.Value.x, s.Value.y), ring, heal) :
                new ArenaHudLayout(Screen.width, Screen.height, Screen.safeArea, ring, heal);
        }

        private void QueueNpcAction(NpcAction action)
        {
            NpcAgent npc = _game.NearestNpc();
            if (npc != null) _pendingNpcActions.Enqueue(new KeyValuePair<int, NpcAction>(npc.Id, action));
        }

        /// <summary>
        /// Combat v2: a villager's announced blow is shown while the Core counts its warning ticks. He turns to the
        /// player, and the ground his blow reaches is marked with the same red disc the bear and the Rattler use.
        /// Presentation only: the Core alone decides whether the blow lands.
        /// </summary>
        private void ProjectVillagerWarning(NpcAgent npc, Transform visual, float x, float z)
        {
            _npcBlowWarnings.TryGetValue(npc.Id, out Transform disc);
            if (npc.Memory.Health <= 0 || npc.WindupTicks <= 0)
            {
                if (disc != null && disc.gameObject.activeSelf) disc.gameObject.SetActive(false);
                return;
            }
            var toPlayer = new Vector3((_game.PlayerXmm - npc.Xmm) / 1000f, 0f, (_game.PlayerZmm - npc.Zmm) / 1000f);
            if (toPlayer.sqrMagnitude > .001f) visual.rotation = Quaternion.LookRotation(toPlayer);
            if (disc == null)
            {
                float width = CombatV2Rules.EnemyImpactReachMm * .002f;
                disc = Shape(PrimitiveType.Cylinder, "ARE_Villager_Blow_Warning_" + npc.Id, Vector3.zero,
                    new Vector3(width, .012f, width), new Color(.9f, .12f, .06f));
                _npcBlowWarnings[npc.Id] = disc;
            }
            disc.position = new Vector3(x, .04f + WalkSurfaceHeight(x, z), z);
            if (!disc.gameObject.activeSelf) disc.gameObject.SetActive(true);
        }

        /// <summary>Rebuild the three existing social actors from their Core identities and persistent memories.</summary>
        private void BuildNpcVisuals()
        {
            foreach (Transform visual in _npcVisuals.Values) if (visual != null) Destroy(visual.gameObject);
            _npcVisuals.Clear();
            foreach (Transform warning in _npcBlowWarnings.Values)
            {
                if (warning == null) continue;
                // Shape gave the disc a material of its own; it has no other owner and goes with the disc.
                Renderer discRenderer = warning.GetComponent<Renderer>();
                if (discRenderer != null && discRenderer.sharedMaterial != null) Destroy(discRenderer.sharedMaterial);
                Destroy(warning.gameObject);
            }
            _npcBlowWarnings.Clear();
            // The original private NPC prefabs refer to a missing legacy controller GUID.
            // Reuse the existing imported, humanoid MoveMagnitude-capable controller solely for presentation.
            var sharedNpcLocomotion = _entryProfile
                ? Resources.Load<RuntimeAnimatorController>("ARE/Visuals/EntryMelee") : null;
            foreach (NpcAgent npc in _game.Npcs)
            {
                Color color = npc.Id == 0 ? new Color(0.24f, 0.55f, 0.53f) :
                    (npc.Id == 1 ? new Color(0.65f, 0.49f, 0.23f) : new Color(0.40f, 0.45f, 0.65f));
                Transform visual = Shape(PrimitiveType.Capsule, "ARE_NPC_" + npc.Id,
                    new Vector3(npc.Xmm / 1000f, 1f, npc.Zmm / 1000f), new Vector3(0.8f, 1f, 0.8f), color);
                if (!_entryProfile || !BindCampFigure(visual, npc))
                    PassiveArtVisuals.TryBindGrounded(visual, "Npc" + npc.Id, GroundHeight(npc.Xmm / 1000f, npc.Zmm / 1000f));
                foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
                {
                    if (sharedNpcLocomotion != null && PassiveArtVisuals.NeedsSharedLocomotion(animator))
                        animator.runtimeAnimatorController = sharedNpcLocomotion;
                    animator.applyRootMotion = false;
                }
                // Bound art stands on the flat Core plane; lift the whole visual onto visible village paving.
                visual.position += Vector3.up * WalkSurfaceHeight(visual.position.x, visual.position.z);
                RegisterActorMotion(visual);
                _npcVisuals.Add(npc.Id, visual);
            }
        }

        /// <summary>Queue inputs for the authoritative fixed simulation tick.</summary>
        private void PollInputs()
        {
            ArenaHudLayout layout = CurrentHudLayout();
            if (_game.CombatV2) _game.SetGuard(false); // any panel or scene that takes the input lowers the guard
            if (_game.GameOver)
            {
                ResetWorldInteractions();
                ReleasePresentationTouches();
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase != TouchPhase.Began || !layout.IsWithinSafeArea(touch.position))
                        continue;
                    if (layout.HitTest(layout.ToGuiTouch(touch.position), true, false, false, false)
                        == ArenaHudControl.Restart)
                    {
                        Restart();
                        return;
                    }
                }
                if (!Application.isMobilePlatform && Input.GetMouseButtonDown(0) &&
                    layout.HitTest(layout.ToGuiTouch(Input.mousePosition), true, false, false, false) == ArenaHudControl.Restart)
                { Restart(); return; }
                if (Input.GetKeyDown(KeyCode.R)) Restart();
                return;
            }

            if (RavenFilmOpen || _ravenFilmReceiptPending) { _game.SetMoveInput(0, 0); ReleasePresentationTouches(); if(RavenFilmOpen)_ravenFilm.transform.SetAsLastSibling(); return; }
            if (PollArrivalScene()) return;
            if (_villageBoardOpen && PollVillageBoardInput(layout)) return;
            if (_sitePanelOpen && PollVillageSiteInput(layout)) return;
            if (_orselPanelOpen && PollOrselInput(layout)) return;
            if (PollWorldConversation(layout)) return;
            if (PollMenuInput()) return;
            bool pilgrim = OnPilgrimPath;
            if (!pilgrim && PollRoadInput(layout)) { ReleasePresentationTouches(); return; }
            // An already open journal is read-only on a pilgrimage, but must remain closable.
            if ((!pilgrim || _hungerJournalOpen) && PollHungerInput(layout)) { HaltMoveInput(); ReleasePresentationTouches(); return; }
            if (!pilgrim && PollVillageBoardInput(layout)) { ReleasePresentationTouches(); return; }
            if (!pilgrim && PollVillageSiteInput(layout)) { ReleasePresentationTouches(); return; }
            if (!pilgrim && PollOrselInput(layout)) { ReleasePresentationTouches(); return; }
            if (!pilgrim && PollRattlerInput(layout)) { ReleasePresentationTouches(); return; }
            _combatSelection.BeginFrame();
            _combatSelection.Invalidate(_game, CombatSelectionRadiusMm);
            if (_combatSelection.Current.HasValue && !TryCombatReticle(layout, out _)) _combatSelection.LoseDisplay();
            long x = 0, z = 0;
            bool nearNpc = _game.NearestNpc() != null;
            bool hasMastery = _game.Progression.UnspentMasteryPoints > 0;
            // Mara's ration panel exists only while its single decision is open (story village).
            bool campOpen = _game.CampPanelVisible;
            bool canTakeRation = _game.Progression.EntryAct == 2 && campOpen;
            bool canDonate = _game.CanDonateCampRation;
            if (_cameraRig != null)
            {
                if (!Application.isMobilePlatform && Input.mouseScrollDelta.y != 0f &&
                    layout.IsWithinSafeArea(Input.mousePosition) &&
                    !layout.BlocksCameraGesture(layout.ToGuiTouch(Input.mousePosition), false,
                        nearNpc, campOpen, hasMastery, canTakeRation, canDonate) &&
                    !BlocksActionHudCameraGesture(layout, layout.ToGuiTouch(Input.mousePosition)))
                    _cameraRig.ZoomSteps(Input.mouseScrollDelta.y);
                PollMouseOrbit(layout);
                _cameraRig.BeginTouchFrame();
            }
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 10000;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 10000;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) z += 10000;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) z -= 10000;

            bool capturedFingerPresent = false, guardFingerPresent = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                bool insideSafeArea = layout.IsWithinSafeArea(touch.position);
                Vector2 guiPoint = layout.ToGuiTouch(touch.position);
                // Only a new touch can select a button. The held movement
                // finger keeps its ownership outside MOVE and SafeArea.
                ArenaHudControl control = touch.phase == TouchPhase.Began && insideSafeArea
                    ? layout.HitTest(guiPoint, false,
                        nearNpc, campOpen, hasMastery, canTakeRation, canDonate)
                    : ArenaHudControl.None;

                if (!pilgrim && control == ArenaHudControl.None && touch.phase == TouchPhase.Began && insideSafeArea &&
                    !layout.BlocksCameraGesture(guiPoint, false, nearNpc, campOpen, hasMastery, canTakeRation, canDonate) &&
                    !BlocksActionHudCameraGesture(layout, guiPoint) &&
                    TryTapWorldTarget(touch.position, guiPoint))
                {
                    if (_worldConversation != null) break;
                    continue;
                }

                if (_cameraRig != null)
                {
                    bool freeWorld = insideSafeArea && !layout.BlocksCameraGesture(guiPoint, false,
                        nearNpc, campOpen, hasMastery, canTakeRation, canDonate) && !BlocksActionHudCameraGesture(layout, guiPoint);
                    if (!pilgrim && freeWorld && control == ArenaHudControl.None && touch.phase == TouchPhase.Began)
                        BeginCombatWorldTap(layout, touch.fingerId, touch.position);
                    _cameraRig.ObserveTouch(touch.fingerId, touch.phase, guiPoint, freeWorld);
                }

                if (!pilgrim && _game.CombatV2 && (touch.fingerId == _guardFinger || (control == ArenaHudControl.Skill2 && touch.phase == TouchPhase.Began)))
                {
                    // SCHUTZ is held, not tapped: this finger guards until it lifts.
                    _guardFinger = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled ? -1 : touch.fingerId;
                    if (_guardFinger >= 0) guardFingerPresent = true;
                    continue;
                }

                Vector2 direction;
                if (_movementTouch.TryMove(touch.fingerId, touch.phase, guiPoint,
                    layout, control, out direction))
                {
                    capturedFingerPresent = true;
                    x = (long)(direction.x * 10000f);
                    z = (long)(direction.y * 10000f);
                    continue;
                }

                if (touch.phase == TouchPhase.Began && insideSafeArea && (!pilgrim || PilgrimHudControl(control))) RouteHudControl(control);
                if (MenuOpen) break;
            }

            // Desktop: a left click selects the same layout target a touch would (movement stays on WASD).
            if (!Application.isMobilePlatform && Input.touchCount == 0 && Input.GetMouseButtonDown(0) &&
                layout.IsWithinSafeArea(Input.mousePosition))
            {
                ArenaHudControl clicked = layout.HitTest(layout.ToGuiTouch(Input.mousePosition), false,
                    nearNpc, campOpen, hasMastery, canTakeRation, canDonate);
                if (!pilgrim && clicked == ArenaHudControl.None &&
                    !layout.BlocksCameraGesture(layout.ToGuiTouch(Input.mousePosition), false, nearNpc, campOpen, hasMastery, canTakeRation, canDonate) &&
                    !BlocksActionHudCameraGesture(layout, layout.ToGuiTouch(Input.mousePosition)) &&
                    !TryTapWorldTarget(Input.mousePosition, layout.ToGuiTouch(Input.mousePosition)))
                    TapCombatTargetWithMouse(layout, Input.mousePosition);
                if (!pilgrim && _game.CombatV2 && clicked == ArenaHudControl.Skill2) _guardMouse = true;
                else if (clicked != ArenaHudControl.Move && (!pilgrim || PilgrimHudControl(clicked))) RouteHudControl(clicked);
            }
            if (!Input.GetMouseButton(0)) _guardMouse = false;
            if (!guardFingerPresent) _guardFinger = -1;

            // Release if the OS dropped the tracked finger without Ended/Canceled.
            if (_movementTouch.IsCaptured && !capturedFingerPresent) _movementTouch.Reset();
            if (_cameraRig != null) _cameraRig.EndTouchFrame();
            if (!pilgrim && !MenuOpen && _worldConversation == null) FinishCombatWorldTap(layout);
            if (MenuOpen || _worldConversation != null) { _game.SetMoveInput(0, 0); return; }

            if (_scriptedMove.HasValue) { x = _scriptedMove.Value.x; z = _scriptedMove.Value.z; }
            else CameraRelativeMove(ref x, ref z);
            _game.SetMoveInput(x, z);
            _moveWorldX = x; _moveWorldZ = z;
            if (pilgrim) return;
            if (_game.CombatV2)
            {
                _game.SetGuard(_guardFinger >= 0 || _guardMouse || _scriptedGuard || Input.GetKey(KeyCode.Alpha3));
                if (Input.GetKeyDown(KeyCode.Space)) _pendingDodge = true;
                if (Input.GetKeyDown(KeyCode.Q)) _pendingFlask = true;
                if (Input.GetKeyDown(KeyCode.X) && _game.Progression.Healing.Learned) _pendingHeal = true;
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) QueueSelectedSkillInput(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) QueueSelectedSkillInput(1);
            if (Input.GetKeyDown(KeyCode.Alpha3) && !_game.CombatV2) QueueSelectedSkillInput(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) QueueSelectedSkillInput(3);
            if (Input.GetKeyDown(KeyCode.E))
            {
                // #277 step 2: the checkpoint lantern takes the interaction key while the hero stands at it.
                if (_game.NearCheckpointLantern) _pendingLantern = true;
                else _pendingPickup = true;
            }
            // #277 step 4: the flask's upgrade at the same lantern (touch and mouse use its button).
            if (Input.GetKeyDown(KeyCode.U) && _game.NearCheckpointLantern) _pendingFlaskUpgrade = true;
            if (Input.GetKeyDown(KeyCode.F5)) _pendingMastery.Enqueue(MasteryPath.Might);
            if (Input.GetKeyDown(KeyCode.F6)) _pendingMastery.Enqueue(MasteryPath.Vitality);
            if (Input.GetKeyDown(KeyCode.F7)) _pendingMastery.Enqueue(MasteryPath.Resolve);
            if (Input.GetKeyDown(KeyCode.R)) Restart();
            if (Input.GetKeyDown(KeyCode.F)) QueueNpcAction(NpcAction.Greet);
            if (Input.GetKeyDown(KeyCode.V)) QueueNpcAction(NpcAction.Help);
            if (Input.GetKeyDown(KeyCode.B)) QueueNpcAction(NpcAction.Attack);
            if (Input.GetKeyDown(KeyCode.H)) QueueNpcAction(NpcAction.Rob);
            // Shortcuts follow the ration panel: once Mara's rations are decided, neither key acts any more.
            if (Input.GetKeyDown(KeyCode.T) && _game.Progression.EntryAct == 2 && _game.CampPanelVisible) _pendingTakeRation = true;
            if (Input.GetKeyDown(KeyCode.G) && _game.CampPanelVisible) _pendingCampDonation = true;
        }

        private bool CanQueueCombatInput() => _game != null && !_game.GameOver && !_storageFault && !_appPaused && !_appUnfocused &&
            !SimulationPaused && _resourceLand == null && !OnPilgrimPath;

        // Existing explicit admission remains available; selected UI uses the captured token below, never a recaptured ID.
        private bool QueueSkillInput(int slot, int? requestedTargetId = null)
        {
            if (!CanQueueCombatInput()) return false;
            PendingSkillIntent intent = new PendingSkillIntent(slot);
            if (requestedTargetId.HasValue &&
                !PendingSkillIntent.TryExplicit(_game, slot, requestedTargetId.Value, out intent)) return false;
            _pendingSkills.Enqueue(intent);
            return true;
        }

        private bool QueueSelectedSkillInput(int slot)
        {
            if (!CanQueueCombatInput() || !_combatSelection.TryIntent(_game, slot, out var intent)) return false;
            _pendingSkills.Enqueue(intent);
            return true;
        }

        /// <summary>One routing table for touch and mouse; Core actions are only queued, never applied here.</summary>
        private void RouteHudControl(ArenaHudControl control)
        {
            if (control >= ArenaHudControl.MenuCharacter && control <= ArenaHudControl.MenuSettings)
                OpenMenu((int)control - (int)ArenaHudControl.MenuCharacter);
            else if (control >= ArenaHudControl.CameraCloser && control <= ArenaHudControl.CameraReset)
                ApplyCameraControl((int)control - (int)ArenaHudControl.CameraCloser);
            else if (control >= ArenaHudControl.NpcGreet && control <= ArenaHudControl.NpcRob)
                QueueNpcAction((NpcAction)((int)control - (int)ArenaHudControl.NpcGreet));
            else if (control >= ArenaHudControl.Skill0 && control <= ArenaHudControl.Skill3)
                QueueSelectedSkillInput((int)control - (int)ArenaHudControl.Skill0);
            else if (control >= ArenaHudControl.MasteryMight && control <= ArenaHudControl.MasteryResolve)
                _pendingMastery.Enqueue((MasteryPath)((int)control - (int)ArenaHudControl.MasteryMight));
            else if (control == ArenaHudControl.Donate && _game.CampPanelVisible)
                _pendingCampDonation = true;
            else if (control == ArenaHudControl.TakeRation && _game.Progression.EntryAct == 2 && _game.CampPanelVisible)
            {
                // A first tap only arms the theft; a second tap within three seconds confirms it.
                if (TakeRationArmed) { _pendingTakeRation = true; _takeRationArmedUntil = -1f; }
                else { _takeRationArmedUntil = Time.time + 3f; SetMessage(() => UiText.T("Wirklich eine Ration von Mara stehlen? Zum Bestätigen erneut tippen.")); }
            }
            else if (control == ArenaHudControl.Pickup)
                _pendingPickup = true;
            else if (control == ArenaHudControl.Dodge && _game.CombatV2)
                _pendingDodge = true;
            else if (control == ArenaHudControl.Flask && _game.CombatV2)
                _pendingFlask = true;
            else if (control == ArenaHudControl.Heal && _game.CombatV2 && _game.Progression.Healing.Learned)
                _pendingHeal = true;
        }

        /// <summary>Shared button routing changes only the cosmetic camera; nothing enters the Core action queue.</summary>
        private void ApplyCameraControl(int control)
        {
            if (_cameraRig == null) return;
            if (control == 0) _cameraRig.ZoomSteps(1f);
            else if (control == 1) _cameraRig.ZoomSteps(-1f);
            else if (control == 2) _cameraRig.ResetZoom();
        }

        /// <summary>Restart the checkpoint using the shipped catalog while retaining acquired progression. The Core treats it
        /// as the rest point (#277): full health as before, and the flask refills for free.</summary>
        private void Restart()
        {
            if (_storageFault) return;
            int refilled = _game.RestAtCheckpoint();
            bool rift = _game.RiftFloor > 0;
            string checkpoint = rift ? _game.SaveHealthCheckpoint() : _game.Progression.SaveString();
            var progress = _game.Progression;
            // A Rift restart heals the hero. Defeated actors and their unclaimed drops stay paired.
            if (rift && !CharacterProgression.TryLoad(checkpoint, _journeyMaps, out progress))
            {
                _storageFault = true;
                Debug.LogError("Invalid Glutklamm restart checkpoint. Previous save retained.");
                return;
            }
            WriteCharacterCheckpoint(_game.Progression, checkpoint);
            if (_storageFault) return;
            var next = new ArenaSimulation(rift ? progress.HealthCheckpointSeedOr(DemoSeed) : DemoSeed,
                progress, _game.CryptDepth, InstalledEquipmentCatalog(), PlayJourneyMaps);
            if (rift && !next.ResumeHealthCheckpoint())
            {
                _storageFault = true;
                Debug.LogError("Glutklamm restart does not match the saved encounter.");
                return;
            }
            // Owner 7.12.: a following hunter re-enters beside the player (Core decides); the next checkpoint records it.
            bool rejoined = next.RejoinCompanionAfterRestart();
            var flask = next.Progression.Crafting;
            InstallNewRunPresented(next, () => refilled > 0 ? RefilledFlaskMessage(flask.FlaskCharges, flask.FlaskCapacity) :
                UiText.T("Krypta neu gestartet – Charakterfortschritt bleibt erhalten."));
            if (rejoined) SaveCharacter();
        }

        /// <summary>Commit and read back the next Core-approved checkpoint before switching its presentation.</summary>
        private void AdvanceCrypt()
        {
            if (_storageFault || (_game.Progression.EntryAct < 2 && !_game.CryptCleared) || !_game.AtAnyPassage)
                return;
            if (_game.LootOnGround)
            {
                SetMessage(() => UiText.T("Deine Beute liegt noch hier. Sichere sie vor dem Durchgang."));
                return;
            }
            if (HandlePilgrimGate()) return;
            if(PilotCityActive)return;
            if(OpenWorldPilotRuntimeEnabled&&_game.IsPilotRoadCityPassage)
            {
                // Both original arrival anchors sit beyond their gate trigger. Walking away
                // (including from a cold restored arrival) must not send the hero back through it.
                long dz=_game.PlayerZmm-_game.PrevPlayerZmm;
                bool towardGate=_game.InImmergruen?dz<0||_moveWorldZ< -200:dz>0||_moveWorldZ>200;
                bool idleAtOriginalGate=dz==0&&Math.Abs(_moveWorldZ)<200&&!SuppressPilotCityIdleReturn();
                if((towardGate||idleAtOriginalGate)&&!_pilotCityCancelled&&!StartPilotCity())SetMessage(()=>UiText.T("Der begehbare Zugang zum Stadttor ist derzeit nicht verfügbar."));
                return;
            }
            if(PilotRoadActive)return;
            if(OpenWorldPilotRuntimeEnabled&&_game.IsPilotStationRoadPassage)
            {
                long dz=_game.PlayerZmm-_game.PrevPlayerZmm;
                bool towardGate=_game.InJourney?dz<0||_moveWorldZ< -200:dz>0||_moveWorldZ>200;
                bool idleAtOriginalGate=dz==0&&Math.Abs(_moveWorldZ)<200;
                if((towardGate||idleAtOriginalGate)&&!_pilotRoadCancelled&&!StartPilotRoad())SetMessage(()=>UiText.T("Der begehbare Reisezugang ist derzeit nicht verfügbar."));
                return;
            }
            if (_game.AtNordwechsel && !_game.NordwechselOpen)
            {
                SetMessage(() => PresentedTrackerObjective());
                return;
            }
            ArenaSimulation next = _game.TryTraversePassage();
            if (next != null) PresentPassageArrival(next);
        }

        private void PresentPassageArrival(ArenaSimulation next)
        {
            // Leaving Immergrün at Torschluss (walking out or sent out with the poor): the expelled's hint stays on screen.
            ArenaSimulation previous = _game;
            CommitPassage(next, () => UiText.Dialogue(next.InRavenRefuge ? "Du betrittst die verborgene Zuflucht der Schwarzen Raben." : previous.InRavenRefuge ? "Du kehrst zum Glockenhof zurück." : previous.InImmergruen && previous.ImmergruenCurfew ? ArenaSimulation.ImmergruenLeaveText : next.InKilnYard ? KilnYard.Arrival : next.InCourt && previous.InKilnYard ? "Zurück im Vorhof von Aschenwacht." :
                next.InCourt ? (previous.IsVillage ? "Du kehrst in den Glockenhof von Aschenwacht zurück." : CourtLore.Arrival) :
                next.RiftFloor > 0 ? PresentedRiftObjective(next) :
                next.Progression.HungerStage > 0 || next.Progression.EntryAct == 2 ? ObjectiveText(next) :
                string.Format(UiText.T("Du betrittst {0}. Der Weg fuehrt tiefer."), UiText.English ? LocalizedChapterName(next) : next.ChapterName)));
        }

        private void CommitPassage(ArenaSimulation next, Func<string> message)
        {
            bool walking = ExteriorJoin(next, out float turn, out Vector3 shift);
            // The destination owns the surviving HP. A progression-only save can
            // heal a wounded player on the first cold start on the road or at the mill.
            // The first court shares the crypt's act but owns a new progression.
            // Its first automatic save must already carry any surviving wound.
            bool fromCrypt = next.InCourt && !_game.InCourt && _game.Progression.EntryAct == 1 &&
                _game.CryptCleared && _game.AtWorldPassage;
            bool carryWound = (walking || fromCrypt) && next.PlayerHealth < next.MaxPlayerHealth;
            if (carryWound || OnPilgrimPath || next.RiftFloor > 0 || _game.RiftFloor > 0 ||
                next.InRavenRefuge || _game.InRavenRefuge)
                WriteCharacterCheckpoint(next.Progression, next.SaveHealthCheckpoint());
            else SaveCharacter(next.Progression);
            if (_storageFault) return;
            // Bring the start of the final walking step into the receiving
            // district's axes too. Its saved position already owns the end.
            Vector3? lastFoot = walking && OnPilgrimPath ? _pilgrimStepFrom : null;
            if (walking) RegisterArea(true);
            InstallChapter(next, message, walking);
            if (lastFoot.HasValue)
            {
                _pilgrimStepFrom = Quaternion.Euler(0, turn, 0) * lastFoot.Value + shift;
                _pilgrimLandingTick = next.CurrentTick;
            }
            _regionFade = walking ? 0f : 1f;
            float heroX = next.PlayerXmm / 1000f, heroZ = next.PlayerZmm / 1000f;
            _hero.position = new Vector3(heroX, 1.05f + HeroFloor(heroX, heroZ), heroZ);
            if (walking && turn != 0f)
                _hero.rotation = Quaternion.Euler(0, turn, 0) * _hero.rotation;
            if (_cameraRig != null)
            {
                RefreshCameraOccluders();
                if (walking) _cameraRig.ContinueExteriorView(turn, shift);
                else _cameraRig.SnapToTarget();
            }
            if (walking) _refreshExteriorSite = true;
        }

        /// <summary>Install an already-created Core world, discard queued old-world inputs and rebuild projections.</summary>
        private void InstallNewRun(ArenaSimulation next, string message) =>
            InstallNewRunPresented(next, () => UiText.Dialogue(message));

        private void InstallNewRunPresented(ArenaSimulation next, Func<string> message) =>
            InstallChapter(next, message, false);

        private void InstallChapter(ArenaSimulation next, Func<string> message, bool walking)
        {
            ResetWorldInteractions();
            HidePilotEscort();
            _pilgrimStepFrom = null;
            _pilgrimLandingTick = null;
            _game = next;
            _actorAnimations.Clear();
            RegisterActorMotion(_hero);
            _passageAnnounced = false;
            BuildChapterScenery();
            RefreshResourceLandGate();
            BuildPlacedLayer();
            BuildVillageEconomy();
            BuildRegionalDetails();
            BuildRegionalWorker();
            // Travel replaces the scenery, including the gate lights.
            BuildVillageLights();
            ApplyEntryLighting();
            CancelPendingCombatInput();
            _pendingMastery.Clear();
            _pendingPickup = false;
            _pendingLantern = false;
            _pendingFlaskUpgrade = false;
            _pendingFlaskRecipe = -1;
            _pendingDodge = false; _pendingFlask = false; _pendingHeal = false; _guardFinger = -1; _guardMouse = false;
            ResetOrselPanel();
            _pendingCampDonation = false;
            _pendingTakeRation = false;
            _pendingNpcActions.Clear();
            _pendingHungerAction = -1;
            _pendingHunterAction = -1;
            _pendingCompanionAction = -1;
            ClearRoadVisuals(); ClearRattlerVisuals();
            _roadVisualAct = -1;
            _hungerJournalOpen = false;
            // On a walking join keep held movement and fractional time only; combat input was cleared above.
            if (!walking) { ReleasePresentationTouches(); _accumulator = 0f; }
            ClearBossWarning();
            foreach (Transform t in _monsterVisuals.Values) if (t != null) Destroy(t.gameObject);
            foreach (Transform t in _lootVisuals.Values) if (t != null) Destroy(t.gameObject);
            ReleaseLootMaterials();
            _monsterVisuals.Clear();
            _combatProjectedActors.Clear();
            _lootVisuals.Clear();
            ClearSupplyVisuals();
            _stationaryLootVisuals.Clear();
            ResetCombatFeel();
            _shownLevel = System.Numerics.BigInteger.MinusOne;
            foreach (MonsterState monster in _game.Monsters) SpawnMonster(monster);
            BuildNpcVisuals();
            SetMessage(() => message() + " / " + LocalizedChapterName(next));
            RebuildAtmosphere();
            RefreshPostProcessing();
        }

        private static string RefilledFlaskMessage(int charges, int capacity) =>
            string.Format(UiText.T("Flasche {0}/{1} – aufgefüllt."), charges, capacity);

        private static string PresentedLanternMessage(CheckpointLanternResult result, int charges, int capacity)
        {
            if (!UiText.English) return result.Text;
            if (result.Refilled > 0) return UiText.T("Du rastest an der Glockenlaterne. ") + RefilledFlaskMessage(charges, capacity);
            return UiText.T(result.Text);
        }

        private static string PresentedExcessFlaskMessage(int returned)
        {
            CraftingRules.PotionRecipe(PotionType.Heal, out _, out int first, out _, out int second);
            return string.Format(UiText.T("Flasche voll: {0} überzählige Heiltränke wieder zu Zutaten (je {1} Aschenflieder, {2} Glutklee)."),
                returned, first, second);
        }

        private void ProcessPickup(Func<bool> collect = null)
        {
            bool hadFieldPauldron = _game.Progression.Equipment.FieldPauldronOwned;
            bool pickedUp = collect == null ? _game.TryCollectLoot() : collect();
            SetMessage(() => pickedUp ? PickupMessage() : UiText.T("Keine Beute in Reichweite."));
            if (!hadFieldPauldron && _game.Progression.Equipment.FieldPauldronOwned)
            {
                SetMessage(() => UiText.T("Feldschulter der Heilerin geborgen. Du kannst sie in der Tasche anlegen."));
                _selectedItem = _game.Progression.Items.Count;
                _inventoryPage = _selectedItem / InventoryPageSize;
            }
            if (pickedUp && _game.LastGearFind != RegionalRelic.None)
            {
                // Aschenwacht's rare gear and the Nachtvesper ride on ordinary loot (owner 2026-11-26).
                var found = _game.LastGearFind;
                SetMessage(() => UiText.T("Unter der Beute: ") + UiText.T(RegionalRelics.Name(found)) + UiText.T("! Anlegen kannst du es in der Tasche."));
                int index = OwnedRegionalRelics().IndexOf(found);
                _selectedItem = _game.Progression.Items.Count + (_game.Progression.Equipment.FieldPauldronOwned ? 1 : 0) + index;
                _inventoryPage = _selectedItem / InventoryPageSize;
            }
            if (collect == null && !pickedUp && _game.CanClaimRegionalRelic)
            {
                var regional = TakeRegionalRelic();
                pickedUp = regional.Accepted;
                SetCanonicalMessage(regional.Text);
            }
            if (pickedUp) SaveCharacter();
        }

        /// <summary>Consume ordered player requests on the established 100-ms tick, then interpolate presentation.</summary>
        public void SaveNpcControllerChange() { SaveCharacter(); }

        private void Update()
        {
            // Each step of the frame is contained by its own circuit breaker (FrameStepBreaker.cs, open beta 2026-12-16).
            if (StepClosed(FrameStep.Watcher)) try { UpdateNeuroWaechter(); RescaleWorldIfResized(); StepOk(FrameStep.Watcher); } catch (Exception e) { StepFailed(FrameStep.Watcher, e); }
            _stepTicksThisFrame = 0;
            BeginExteriorUpdate();
            var impactAtmosphere = _atmosphere;
            _nativeCombatEffectFrame = OpenWorldPilotRuntimeEnabled && _entryProfile && _resourceLand == null;
            if (impactAtmosphere != null)
                impactAtmosphere.BeginExteriorHitFrame(_nativeCombatEffectFrame);
            bool arenaFrame;
            try { arenaFrame = UpdateNativeFrame(); }
            finally
            {
                _nativeCombatEffectFrame = false;
                try { PresentExterior(); }
                finally { if (impactAtmosphere != null) impactAtmosphere.FlushExteriorHitFrame(); }
            }
            // One sample per Update, including frames owned by an expedition or a parked route.
            if (StepClosed(FrameStep.Performance)) try { UpdatePerformanceProbes(arenaFrame); StepOk(FrameStep.Performance); } catch (Exception e) { StepFailed(FrameStep.Performance, e); }
        }

        /// <returns>True when the ordinary arena step and entity counters apply.</returns>
        private bool UpdateNativeFrame()
        {
            if (_storageFault)
            {
                CancelPendingCombatInput();
                if (_resourceHudCanvas != null) _resourceHudCanvas.enabled = false;
                UpdateHud();
                // The expedition parked the village canvas. Show only its storage-fault panel:
                // UpdateHud already disables the actual village gameplay and defeat controls.
                if (_resourceLand != null && _hudCanvas != null) _hudCanvas.enabled = true;
                return false;
            }
            // The Wildwood runs its whole frame here; a failing or resting Wildwood holds still instead of throwing each frame,
            // and the arena path never runs in its place (review of #432).
            if (StepClosed(FrameStep.ResourceLand))
            {
                try
                {
                    bool handled = PollResourceLand();
                    if (handled && _pilotNorthLandingPending) PublishPilotNorthLanding();
                    StepOk(FrameStep.ResourceLand);
                    if (handled) { CancelPendingCombatInput(); return false; }
                }
                catch (Exception e) { CancelPendingCombatInput(); StepFailed(FrameStep.ResourceLand, e); return false; }
            }
            else if (_resourceLand != null || _resourceBusy || PilotBridgeActive || PilotRoadActive || PilotCityActive || PilotHiddenFjordActive)
            { CancelPendingCombatInput(); return false; }
            _regionFade = Mathf.Max(0f, _regionFade - Time.deltaTime / 0.75f);
            // A pending movement needs this frame's input. A menu, a release or
            // reversing the stick must not carry the last eastbound sample across.
            if (_villageBridgeStep.HasValue) _moveWorldX = _moveWorldZ = 0;
            if (StepClosed(FrameStep.Input)) try { PollInputs(); StepOk(FrameStep.Input); } catch (Exception e) { StepFailed(FrameStep.Input, e); HaltMoveInput(); }
            else HaltMoveInput();
            if (_villageBridgeStep.HasValue)
            {
                var step = _villageBridgeStep.Value;
                _villageBridgeStep = null;
                if (OpenWorldPilotBridge.WantsDeparture(_moveWorldX, _moveWorldZ) &&
                    _game == step.source && _game.CurrentTick == step.tick && !SimulationPaused &&
                    _resourceLand == null && ResourceLandExpedition.CanDepart(_game) && QueueResourceLand())
                {
                    // Submit the anchor on its own, before a held finger spends the first bridge tick.
                    CancelPendingCombatInput();
                    FollowHeroLight();
                    UpdateWorldCamera();
                    UpdateHud();
                    UpdateMenu();
                    return false;
                }
            }
            // The modal menu pauses the deterministic simulation; no ticks accumulate while it is open.
            if (SimulationPaused || _appPaused || _appUnfocused || _game.GameOver) CancelPendingCombatInput();
            if (!SimulationPaused) _accumulator += Mathf.Min(Time.deltaTime, 0.25f);
            // A resting simulation holds the world still: it must not run on while the player cannot act on it.
            if (!StepClosed(FrameStep.Simulation)) _accumulator = 0f;
            else try
            {
            int steps = 0;
            while (!SimulationPaused && _accumulator >= TickSeconds && steps < CatchUpLimit)
            {
                _accumulator -= TickSeconds;
                steps++;
                if (OnPilgrimPath)
                {
                    if (StepPilgrimPath()) break;
                    continue;
                }
                var worldInteraction = _pendingWorldInteraction;
                _pendingWorldInteraction = null;
                var previousWorld = _game;
                worldInteraction?.Invoke();
                if (_storageFault || _game != previousWorld || RavenFilmOpen) break;
                ProcessCompanionAction();
                if (_storageFault) break;
                ProcessVillageGift();
                if (_storageFault) break;
                ProcessVillageSiteGift();
                if (_storageFault) break;
                ProcessOrselChoice();
                if (_storageFault) break;
                if (_pendingHunterAction >= 0)
                {
                    var hunter = _game.InteractHunter(_pendingHunterAction == 1); _pendingHunterAction = -1;
                    _atmosphere.AcceptedSpeech(hunter);
                    SetCanonicalMessage(hunter.Accepted ? hunter.Text : "Gehe direkt zum Jaeger.");
                    if (hunter.Accepted) SaveCharacter();
                }
                if (_pendingHungerAction >= 0)
                {
                    var action = (HungerAction)_pendingHungerAction;
                    var boundId = AuthoredHungerBinding.ActionId(action);
                    var story = action == HungerAction.ClaimRegionalRelic ? TakeRegionalRelic() :
                        boundId != null ? AuthoredHungerBinding.Execute(_game, boundId) : _game.ActOnHunger(action);
                    _pendingHungerAction = -1;
                    SetMessage(() => PresentedStoryResult(action, story));
                    _atmosphere.AcceptedSpeech(story);
                    if (story.Accepted) SaveCharacter();
                    if (_storageFault) break;
                }
                while (_pendingNpcActions.Count > 0)
                {
                    KeyValuePair<int, NpcAction> request = _pendingNpcActions.Dequeue();
                    SocialResult result = _game.InteractNpc(request.Key, request.Value);
                    _atmosphere.AcceptedSpeech(result);
                    if (!string.IsNullOrEmpty(result.Text)) SetMessage(() => PresentedNpcResult(result));
                    if (result.Accepted) SaveCharacter();
                    if (_storageFault) break;
                }
                if (_storageFault) break;
                if (_pendingTakeRation)
                {
                    _pendingTakeRation = false;
                    SocialResult theft = _game.TakeCampRation();
                    _atmosphere.AcceptedSpeech(theft);
                    if (!string.IsNullOrEmpty(theft.Text)) SetCanonicalMessage(theft.Text);
                    if (theft.Accepted) SaveCharacter();
                    if (_storageFault) break;
                }
                if (_pendingCampDonation)
                {
                    _pendingCampDonation = false;
                    SocialResult donation = _game.DonateCampRation();
                    _atmosphere.AcceptedSpeech(donation);
                    SetMessage(() => !string.IsNullOrEmpty(donation.Text) ? PresentedSocialText(donation) :
                        UiText.T("Nur direkt bei Mara kannst du eine Lagerration abgeben."));
                    if (donation.Accepted) SaveCharacter();
                    if (_storageFault) break;
                }
                while (_pendingMastery.Count > 0)
                {
                    MasteryPath path = _pendingMastery.Dequeue();
                    bool spent = _game.Progression.TrySpendMastery(path);
                    SetMessage(() => spent ? UiText.T("Meisterschaft verteilt: ") + MasteryName(path) : UiText.T("Keine Meisterschaftspunkte frei."));
                    if (spent) SaveCharacter();
                }
                // Steering keeps the combo (owner 2026-12-12, #324); a dodge, heal or flask ends it.
                _meleeChain.Observe(_game, _pendingDodge || _pendingHeal || _pendingFlask);
                bool hasFollowUp = _meleeChain.TryTakeReady(_game, out var followUp);
                while (hasFollowUp || _pendingSkills.Count > 0)
                {
                    PendingSkillIntent intent = hasFollowUp ? followUp : _pendingSkills.Dequeue();
                    hasFollowUp = false;
                    int slot = intent.Slot;
                    if (_meleeChain.Buffer(_game, intent)) continue;
                    System.Numerics.BigInteger previousRank = _game.Progression.PracticeLevel(slot);
                    SkillResult outcome = intent.Activate(_game);
                    _atmosphere.Skill(outcome, slot, _game);
                    // Combat v2: the swing starts now; its hit is presented on the impact tick below.
                    if (_game.CombatV2) PresentActionStart(outcome, intent); else PresentAbility(outcome, slot);
                    SetMessage(() => PresentedSkillFeedback(outcome, slot, _game.Progression));
                    bool learned = _game.Progression.PracticeLevel(slot) > previousRank;
                    if (learned) AppendMessage(() => UiText.T(" / Durch Uebung gewachsen: Rang ") + _game.Progression.PracticeLevel(slot));
                    if (outcome.Kills > 0 || learned || outcome.WeaponLevelUps > 0) SaveCharacter();
                }
                if (_pendingDodge)
                {
                    _pendingDodge = false;
                    if (_game.StartDodge(_moveWorldX, _moveWorldZ)) PresentDodge(_moveWorldX == 0 && _moveWorldZ == 0);
                    else SetCanonicalMessage(_game.Stamina < _game.DodgeStaminaCost ? "Zu erschöpft zum Ausweichen." : "Erst die laufende Bewegung beenden.");
                }
                if (_pendingFlask)
                {
                    _pendingFlask = false;
                    if (_game.DrinkPotion(PotionType.Heal)) SetMessage(() => UiText.T("Du setzt einen Heiltrank an …"));
                    else SetCanonicalMessage(_game.Progression.Crafting.FlaskCharges == 0 ? HealingFlask.EmptyLabel : "Erst die laufende Bewegung beenden.");
                }
                if (_pendingHeal)
                {
                    _pendingHeal = false;
                    HealResult cast = _game.CastWundschluss();
                    SetMessage(() => LocalizedHealFeedback(cast));
                    if (cast.Activated) PresentCastStart(cast);
                }
                if (_pendingLantern)
                {
                    _pendingLantern = false;
                    CheckpointLanternResult lantern = _game.UseCheckpointLantern();
                    var flask = _game.Progression.Crafting;
                    SetMessage(() => PresentedLanternMessage(lantern, flask.FlaskCharges, flask.FlaskCapacity));
                    RefreshCheckpointLantern();
                    if (lantern.Accepted) { CancelPendingCombatInput(); ResetLootVisuals(); SaveCharacter(); }
                    if (_storageFault) break;
                }
                if (_pendingFlaskUpgrade)
                {
                    ProcessFlaskUpgrade();
                    RefreshCheckpointLantern();
                    if (_storageFault) break;
                }
                if (_pendingFlaskRecipe >= 0)
                {
                    ProcessFlaskRecipe();
                    if (_storageFault) break;
                }
                if (_pendingPickup)
                {
                    _pendingPickup = false;
                    ProcessPickup();
                }
                long oldX = _game.PlayerXmm, oldZ = _game.PlayerZmm; int oldHealth = _game.PlayerHealth;
                int potionsBefore = _game.Progression.Crafting.PotionCount(PotionType.Heal), blockedBefore = _game.BlockedAttacks;
                bool guardBefore = _game.GuardRaised;
                var combatBefore = CombatSnapshot.Of(_game);
                for (int slot = 0; slot < _practiceBefore.Length; slot++) _practiceBefore[slot] = _game.Progression.PracticeLevel(slot);
                bool ordinaryHubStep = _game.ActionKind == CombatActionKind.None;
                long stepStart = BeginStepTiming();
                StepObservedSimulation();
                EndStepTiming(stepStart);
                PollSerachBark();
                // #277: a save from before the flask gave its excess heal potions back as herbs on this first step.
                int returned = _game.FlaskExcessConverted;
                if (returned > 0) { SetMessage(() => PresentedExcessFlaskMessage(returned)); SaveCharacter(); }
                if (_game.CombatV2) PresentCombatTick(oldHealth, potionsBefore - returned, blockedBefore, guardBefore);
                if (_game.CombatV2) _atmosphere.ObserveCombat(_game, combatBefore);
                _atmosphere.ObserveTick(_game, oldX, oldZ, oldHealth);
                SaveWeaponLevelUps(); // a shield trains on incoming attacks inside the step
                if ((_game.Progression.Road.Started || _game.Progression.Investigation.Active) && _game.CurrentTick % 10 == 0) SaveCharacter();
                // Companion and NPC victories can award jewelry without producing a player impact.
                // A different save in this tick already updates the saved count and needs no duplicate write.
                else if (!_storageFault && _game.Progression.Jewelry.Count != _savedJewelryCount) SaveCharacter();
                // Only an actual eastbound step can enter. Loading, idling or approaching the sign from the side cannot.
                if (OpenWorldPilotRuntimeEnabled && !_storageFault && _game.IsVillage && _game.InsidePlace == VillagePlace.None &&
                    _game.PlayerXmm > oldX && ResourceLandExpedition.IsVillageGate(_game.PlayerXmm, _game.PlayerZmm) &&
                    OpenWorldPilotBridge.WantsDeparture(_moveWorldX, _moveWorldZ))
                {
                    if (_game.LootOnGround)
                        SetMessage(() => UiText.English ? "Collect the loot before leaving." : "Vor dem Aufbruch die Beute einsammeln.");
                    else if (ResourceLandExpedition.CanDepart(_game))
                    {
                        // Finish drawing this village step before the bridge takes the stick.
                        _villageBridgeStep = (_game, _game.CurrentTick);
                        break;
                    }
                }
                // A gate must be entered by walking; never treat an idle frame or a cold load as a return request.
                if (ordinaryHubStep && _game.ActionKind == CombatActionKind.None &&
                    _game.PlayerHealth == oldHealth && TryWalkPilotHubFromStation(oldX, oldZ)) break;
                if ((_game.Progression.EntryAct >= 2 || _game.CryptCleared) && _game.AtAnyPassage)
                {
                    var source = _game;
                    AdvanceCrypt();
                    // Read held input in the destination's camera basis before
                    // consuming another step. Preserve the clock remainder.
                    if (_game != source || _storageFault || OnPilgrimPath || PilotRoadActive || PilotCityActive) break;
                }
                if (StepVillageDoors()) break;
            }
            StepOk(FrameStep.Simulation);
            }
            catch (Exception e) { StepFailed(FrameStep.Simulation, e); }
            float alpha = Mathf.Clamp01(_accumulator / TickSeconds);
            if (StepClosed(FrameStep.Road)) try { UpdateRoadPresentation(); StepOk(FrameStep.Road); } catch (Exception e) { StepFailed(FrameStep.Road, e); }
            if (StepClosed(FrameStep.Companion)) try { UpdateCompanionPresentation(alpha); StepOk(FrameStep.Companion); } catch (Exception e) { StepFailed(FrameStep.Companion, e); }
            if (StepClosed(FrameStep.Investigation)) try { UpdateInvestigationPresentation(); StepOk(FrameStep.Investigation); } catch (Exception e) { StepFailed(FrameStep.Investigation, e); }
            if (StepClosed(FrameStep.Rattler)) try { UpdateRattlerPresentation(); StepOk(FrameStep.Rattler); } catch (Exception e) { StepFailed(FrameStep.Rattler, e); }
            if (StepClosed(FrameStep.VillageEconomy)) try { UpdateVillageEconomy(SimulationPaused ? 0f : Time.deltaTime); StepOk(FrameStep.VillageEconomy); } catch (Exception e) { StepFailed(FrameStep.VillageEconomy, e); }
            if (StepClosed(FrameStep.Presentation)) try { UpdatePresentation(alpha); StepOk(FrameStep.Presentation); } catch (Exception e) { StepFailed(FrameStep.Presentation, e); }
            if (!OnPilgrimPath && StepClosed(FrameStep.WorldTargets)) try { RefreshWorldTargets(CurrentHudLayout()); StepOk(FrameStep.WorldTargets); } catch (Exception e) { StepFailed(FrameStep.WorldTargets, e); }
            if (StepClosed(FrameStep.Camera)) try { UpdateWorldCamera(); StepOk(FrameStep.Camera); } catch (Exception e) { StepFailed(FrameStep.Camera, e); }
            if (StepClosed(FrameStep.SerachBark)) try { UpdateSerachBark(); StepOk(FrameStep.SerachBark); } catch (Exception e) { StepFailed(FrameStep.SerachBark, e); }
            if (StepClosed(FrameStep.SerachPresence)) try { UpdateSerachPresence(); StepOk(FrameStep.SerachPresence); } catch (Exception e) { StepFailed(FrameStep.SerachPresence, e); }
            if (StepClosed(FrameStep.SerachVoice)) try { UpdateSerachVoice(); StepOk(FrameStep.SerachVoice); } catch (Exception e) { StepFailed(FrameStep.SerachVoice, e); }
            if (StepClosed(FrameStep.Hud)) try { UpdateHud(); StepOk(FrameStep.Hud); } catch (Exception e) { StepFailed(FrameStep.Hud, e); }
            if (StepClosed(FrameStep.Menu)) try { UpdateMenu(); StepOk(FrameStep.Menu); } catch (Exception e) { StepFailed(FrameStep.Menu, e); }
            return true;
        }

        /// <summary>Project actual game state as visuals; never create a second stock owner.</summary>
        private void UpdatePresentation(float alpha)
        {
            RefreshLocalizedWorldSigns();
            RefreshWorldSky();
            RefreshRavenCourt();
            RefreshVillageRoomLight();
            RefreshPostProcessing();
            AnimateVillageLights();
            FollowHeroLight();
            AnimateDungeonLights();
            UpdateRegionalSources();
            UpdateKilnYard();
            UpdateAschbeter();
            UpdateTotenhainWatch();
            UpdateSerachEmbers();
            UpdateMemorySnapshots();
            ReportFullyDrawnWhenPlayable();
            UpdateOrselFigure();
            UpdateCombatFeel();
            UpdateFaceLife();
            UpdateHeroClips();
            foreach (var rig in _heroMeleeAnimations)
                HcapHeroProjection.Bind(rig)?.Project(_game, alpha, SimulationPaused);
            if (_chainGrip != null)
                _chainGrip.ProjectChain(_game, alpha, _moveWorldX != 0 || _moveWorldZ != 0, SimulationPaused);
            for (int index = 0; index < _campRationVisuals.Count; index++)
            {
                Transform ration = _campRationVisuals[index];
                bool visible = index < _game.Progression.Social.CampProvisions;
                if (ration != null && ration.gameObject.activeSelf != visible)
                    ration.gameObject.SetActive(visible);
            }
            foreach (NpcAgent npc in _game.Npcs)
            {
                Transform visual;
                if (!_npcVisuals.TryGetValue(npc.Id, out visual) || visual == null) continue;
                float npcX = Mathf.Lerp(npc.PreviousXmm, npc.Xmm, alpha) / 1000f, npcZ = Mathf.Lerp(npc.PreviousZmm, npc.Zmm, alpha) / 1000f;
                visual.position = new Vector3(npcX, (npc.Memory.Health > 0 ? 1f : 0.25f) + WalkSurfaceHeight(npcX, npcZ), npcZ);
                visual.rotation = npc.Memory.Health > 0 ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f);
                if(npc.Memory.Health>0&&npc.Behavior==NpcBehavior.Observe)
                {
                    var direction=new Vector3((_game.PlayerXmm-npc.Xmm)/1000f,0f,(_game.PlayerZmm-npc.Zmm)/1000f);
                    if(direction.sqrMagnitude>.001f)visual.rotation=Quaternion.LookRotation(direction);
                }
                ProjectVillagerWarning(npc, visual, npcX, npcZ);
                if (_sceneActive && npc.Memory.Health > 0 && _hero != null)
                {
                    // During the paused arrival scene everyone stands still and listens to the conversation at the hero.
                    var toHero = _hero.position - visual.position; toHero.y = 0f;
                    if (toHero.sqrMagnitude > .001f) visual.rotation = Quaternion.LookRotation(toHero);
                    AnimateActor(visual, 0, 0);
                }
                else if (npc.Memory.Health > 0) AnimateActor(visual, npc.Xmm - npc.PreviousXmm, npc.Zmm - npc.PreviousZmm);
            }
            UpdateJourneyPresentation();
            UpdateDungeonPresentation();
            RefreshRegionalAppearance();
            UpdateWoodlandPresentation();
            UpdateEquipmentPresentation();
            if (_worldPassage != null)
            {
                int act = _game.Progression.EntryAct;
                bool open = (act >= 2 && !_game.InCourt && !_game.InKilnYard ? _game.HungerForwardOpen : _game.CryptCleared) && !_game.LootOnGround;
                _worldPassage.gameObject.SetActive(act == 3 || open);
            }
            if ((_game.Progression.EntryAct < 2 || _game.InNordwechselRift) && _game.CryptCleared && !_passageAnnounced)
            {
                _passageAnnounced = true;
                SetCanonicalMessage(!_game.LootOnGround ? "Ein Luftzug streicht durch den Nordbogen. Folge dem Weg." :
                    "Die Krypta wird still. Sichere deine Beute; der Nordbogen fuehrt weiter.");
            }
            if (OnPilgrimPath && _hero != null)
            {
                PresentPilgrim(alpha);
                return;
            }
            // Departure already projected the hero onto the bridge this frame.
            // Interpolating the parked village step here would move them back.
            if (_hero != null && !PilotBridgeActive)
            {
                bool rebase = OpenWorldPilotRuntimeEnabled && _pilotVillageArrivalRebaseTick == _game.CurrentTick;
                if (!rebase) _pilotVillageArrivalRebaseTick = null;
                bool landing = _pilgrimLandingTick == _game.CurrentTick && _pilgrimStepFrom.HasValue;
                if (!landing) _pilgrimLandingTick = null;
                float heroAlpha = rebase || landing ? 1f : alpha;
                float x = Mathf.Lerp(_game.PrevPlayerXmm, _game.PlayerXmm, heroAlpha) / 1000f;
                float z = Mathf.Lerp(_game.PrevPlayerZmm, _game.PlayerZmm, heroAlpha) / 1000f;
                var foot = new Vector3(x, HeroFloor(x, z), z);
                if (landing)
                {
                    if (SimulationPaused) _pilgrimStepFrom = foot;
                    foot = Vector3.Lerp(_pilgrimStepFrom.Value, foot, alpha);
                }
                _hero.position = foot + Vector3.up * 1.05f;
                AnimateActor(_hero, _sceneActive ? 0 : _game.PlayerXmm - _game.PrevPlayerXmm, _sceneActive ? 0 : _game.PlayerZmm - _game.PrevPlayerZmm);
                HoldTargetFacing();
            }
            PresentNormalPilotEscort();
            UpdateHeroCameraContext();
            MonsterState windingWarden = null;
            foreach (MonsterState enemy in _game.Monsters)
            {
                // Only the pulse gets the pulse ring. The warden's swing between two pulses shows like any other swing.
                if (_game.PulseAnnounced(enemy))
                    windingWarden = enemy;
                Transform visual;
                if (!_monsterVisuals.TryGetValue(enemy.Id, out visual) || visual == null) continue;
                if (enemy.Rift != RiftFoe.None && _riftPresentation != null &&
                    _riftPresentation.Project(enemy, _game.RiftBossAwake, _atmosphere))
                {
                    // Same enemy and health, new skeleton. Rebind before movement, hit and death projections.
                    _visualAnimators.Remove(visual);
                    _enemyClips.Remove(enemy.Id);
                    RegisterActorMotion(visual);
                }
                if (enemy.IsDead)
                {
                    _combatProjectedActors.Remove(enemy.Id);
                    // A creature killed while it reels or lies dies from its own pose, not on top of the stance tilt.
                    UndoStancePose(enemy.Id, visual);
                    if (!PresentDeath(enemy.Id, visual) && visual.gameObject.activeSelf) visual.gameObject.SetActive(false);
                }
                else
                {
                    if (!visual.gameObject.activeSelf) visual.gameObject.SetActive(true);
                    _seenAlive.Add(enemy.Id);
                    float x = Mathf.Lerp(enemy.PreviousXmm, enemy.Xmm, alpha) / 1000f;
                    float z = Mathf.Lerp(enemy.PreviousZmm, enemy.Zmm, alpha) / 1000f;
                    visual.position = new Vector3(x, visual.localScale.y * 0.6f + GroundHeight(x,z), z);
                    UndoStancePose(enemy.Id, visual);
                    AnimateActor(visual, enemy.Xmm - enemy.PreviousXmm, enemy.Zmm - enemy.PreviousZmm);
                    ApplyHitReaction(enemy.Id, visual);
                    ApplyStancePose(enemy, visual);
                    UpdateEnemyClips(enemy, visual);
                    if (enemy.Rift != RiftFoe.None) RiftPresentation.FaceStrike(enemy, visual);
                    // This actor's actual projection succeeded. A same-ID replacement cannot borrow an old pose.
                    _combatProjectedActors[enemy.Id] = enemy;
                }
            }
            ProjectBossWarning(windingWarden);
            UpdateLootPresentation();
            foreach (LootState item in _game.GroundLoot)
            {
                if (_lootVisuals.ContainsKey(item.Id)) continue;
                var drop=Shape(PrimitiveType.Sphere, "Loot_" + item.Id,
                    new Vector3(item.Xmm / 1000f, 0.55f + GroundHeight(item.Xmm/1000f,item.Zmm/1000f), item.Zmm / 1000f),
                    Vector3.one * 0.55f, item.Item != null ? AshenUiTheme.RarityColor(item.Item.Rarity) : new Color(0.97f, 0.76f, 0.18f), 0.8f);
                if (_lastShapeMaterial != null) _lootMaterials[item.Id] = _lastShapeMaterial; // the figure's own material goes with it
                var equipment=_game.Progression.Equipment.ForItem(item.Item);
                float floor = GroundHeight(item.Xmm * .001f, item.Zmm * .001f);
                if (item.HasFieldPauldron && TryGroundFieldPauldron(drop, floor))
                {
                    _stationaryLootVisuals.Add(item.Id);
                }
                else if(equipment!=null&&PassiveArtVisuals.TryBindGrounded(drop,equipment.Definition.VisualKey,floor))
                {
                    var art=drop.GetChild(drop.childCount-1);var rs=art.GetComponentsInChildren<Renderer>();var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);
                    art.position+=Vector3.up*(floor+.15f-bounds.min.y);
                }
                else if (PassiveArtVisuals.TryBindGroundedPrefab(drop, BorderlandArt.LoadVisual("SupplySack"), floor))
                {
                    // A generic carried bundle represents the existing receipt, regardless of its upgrade value.
                    drop.GetChild(drop.childCount - 1).name = "GroundedBag";
                    _stationaryLootVisuals.Add(item.Id);
                }
                _lootVisuals.Add(item.Id,drop);
            }
            var stillOnGround = new HashSet<int>();
            foreach (LootState item in _game.GroundLoot) stillOnGround.Add(item.Id);
            var removed = new List<int>();
            foreach (KeyValuePair<int, Transform> entry in _lootVisuals)
            {
                if (!stillOnGround.Contains(entry.Key))
                {
                    if (entry.Value != null) Destroy(entry.Value.gameObject);
                    removed.Add(entry.Key);
                }
                else if (entry.Value != null && !_stationaryLootVisuals.Contains(entry.Key)) entry.Value.Rotate(Vector3.up, 90f * Time.deltaTime);
            }
            foreach (int id in removed)
            {
                _lootVisuals.Remove(id);
                _stationaryLootVisuals.Remove(id);
                ReleaseLootMaterial(id);
            }
        }

        /// <summary>Describe a donation control appropriately on touch or keyboard devices.</summary>
        public static string DonationButtonLabel(bool isMobile)
        {
            return isMobile ? "RATION AN MARA" : "G: RATION AN MARA";
        }

        /// <summary>Translate a Core chapter to a display label without changing its identity or save.</summary>
        public static string DisplayChapterName(ArenaSimulation game)
        {
            if (game == null) throw new ArgumentNullException(nameof(game));
            if (game.InNordwechselRift) return "Glutklamm";
            // In a house of the village the Core names the room; out in the village the display keeps its short name.
            return game.IsVillage && game.InsidePlace == VillagePlace.None ? "Die Aschengrenze" : game.ChapterName;
        }

        /// <summary>Keep defeat instructions accurate for touch and keyboard devices.</summary>
        public static string DefeatPrompt(bool isMobile)
        {
            return isMobile ? "DEFEATED\nTap RESTART" : "DEFEATED\nPress R to restart";
        }

        /// <summary>Render read-only gameplay data and queue player actions; never own game rules.</summary>
        /// <summary>
        /// Region modules (journal, road, subtitles) still draw with IMGUI on top of the uGUI HUD,
        /// using a skin generated from the same Ashen theme so they read as one interface.
        /// </summary>
        private void OnGUI()
        {
            // The fixed arrival scene owns the screen: no journal, choices or subtitles from the IMGUI layer.
            if (!ImguiLayerVisible) return;
            ArenaHudLayout layout = CurrentHudLayout();
            Matrix4x4 previousMatrix = GUI.matrix;
            GUISkin previousSkin = GUI.skin;
            GUI.matrix = layout.GuiMatrix;
            GUI.skin = AshenGuiSkin();
            try
            {
                if(PilotHiddenFjordActive){DrawPilotFjordGuestInteraction(layout);return;}
                if (DrawPilotAlchemistInteraction(layout)) return;
                if (DrawPilotHiddenFjordEscortHint(layout)) return;
                if (DrawWorldConversation(layout)) return;
                if (_villageBoardOpen && DrawVillageBoard(layout)) return;
                if (_sitePanelOpen && DrawVillageSite(layout)) return;
                if (_orselPanelOpen && DrawOrselPanel(layout)) return;
                if (ResourceLandShowsGatherHud) DrawWildwoodGatherHud(layout);
                if (DrawResourceLandHud(layout)) return;
                DrawRoadHud(layout);
                DrawRattlerHud(layout);
                // #277 step 4: rest and flask upgrade at the checkpoint lantern.
                DrawLanternUpgradeHud(layout);
                if (DrawHungerJournal(layout)) { DrawSpeechSubtitle(layout); return; }
                if (DrawVillageBoard(layout)) return;
                if (DrawVillageSite(layout)) return;
                if (DrawOrselPanel(layout)) return;
                DrawVillageDoorHint(layout);
                DrawWorldTargets();
                DrawCombatReticle(layout);
                DrawSpeechSubtitle(layout);
                DrawSerachBark(layout);
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.skin = previousSkin;
            }
        }

        private GUISkin _ashenSkin;

        private GUISkin AshenGuiSkin()
        {
            if (_ashenSkin != null) return _ashenSkin;
            _ashenSkin = Instantiate(GUI.skin);
            Sprite panel = AshenUiTheme.Panel, plain = AshenUiTheme.PanelPlain;
            int pb = Mathf.RoundToInt(panel.border.x), bb = Mathf.RoundToInt(plain.border.x);
            _ashenSkin.box.normal.background = panel.texture;
            _ashenSkin.box.border = new RectOffset(pb, pb, pb, pb);
            _ashenSkin.box.normal.textColor = AshenUiTheme.Parchment;
            _ashenSkin.box.fontSize = 15; _ashenSkin.box.fontStyle = FontStyle.Bold;
            _ashenSkin.box.padding = new RectOffset(14, 14, 10, 10); _ashenSkin.box.wordWrap = true;
            foreach (GUIStyle b in new[] { _ashenSkin.button })
            {
                b.normal.background = plain.texture; b.hover.background = plain.texture; b.active.background = plain.texture;
                b.border = new RectOffset(bb, bb, bb, bb);
                b.normal.textColor = AshenUiTheme.Parchment; b.hover.textColor = Color.white; b.active.textColor = AshenUiTheme.Ember;
                b.fontSize = 14; b.fontStyle = FontStyle.Bold; b.wordWrap = true;
            }
            _ashenSkin.label.normal.textColor = AshenUiTheme.Parchment;
            _labelStyle = new GUIStyle(_ashenSkin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            _smallStyle = new GUIStyle(_ashenSkin.label) { fontSize = 15, wordWrap = true };
            _smallStyle.normal.textColor = new Color(0.86f, 0.84f, 0.80f);
            return _ashenSkin;
        }
    }
}
