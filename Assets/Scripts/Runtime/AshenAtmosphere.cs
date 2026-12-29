using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>Bounded local playback. Audio, particles and preferences never write simulation state.</summary>
    public sealed class AshenAtmosphere : MonoBehaviour
    {
        public const int EffectVoices = 6;
        public const string PreferencePrefix = "ARE_ARPG_audio_v1_";
        private AtmosphereLibrary _library;
        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private readonly float[] _effectGains = new float[EffectVoices];
        private static readonly Vector3 MillWaterSource = new Vector3(7f, 1f, 7f);
        private Matrix4x4 _millDisplay = Matrix4x4.identity;
        private AudioSource _musicA, _musicB, _ambience, _water, _voice, _character, _cue;
        /// <summary>Recorded sentences of a figure's open page (Serach), spoken one after another on their own source.</summary>
        private readonly Queue<AudioClip> _characterLines = new Queue<AudioClip>();
        private float _characterPause;
        /// <summary>Silence between two recorded sentences of one page, in seconds.</summary>
        public const float SentencePause = .3f;
        private readonly AudioSource[] _effects = new AudioSource[EffectVoices];
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Queue<KeyValuePair<int, SpeechLine>> _speech = new Queue<KeyValuePair<int, SpeechLine>>();
        private ParticleSystem _ash, _dust, _sparks;
        private readonly List<(Vector3 point, int count)> _pendingHitMotes = new List<(Vector3, int)>();
        private bool _deferExteriorHitMotes;
        private bool _projectExteriorAudio;
        /// <summary>How far below the hero's middle the mist is born: ground fog lies at knee height, crypt mist around the body.</summary>
        private float _mistDrop;
        private Material _particleMaterial;
        private Texture2D _particleTexture;
        private MaterialPropertyBlock _regionGlow;
        private Transform _hero;
        private int _act = -1, _effectIndex, _stepVariant, _speaker = -1;
        private readonly Dictionary<string, int> _variants = new Dictionary<string, int>();
        /// <summary>Next take of each numbered combat sound; swings and hits go through their takes each on their own.</summary>
        private readonly Dictionary<string, int> _takes = new Dictionary<string, int>();
        /// <summary>Creatures announcing a blow at the hero, reeling or down on the last observed tick (swapped each tick).</summary>
        private HashSet<MonsterState> _winding = new HashSet<MonsterState>(), _reeling = new HashSet<MonsterState>(), _fallen = new HashSet<MonsterState>();
        private HashSet<MonsterState> _nowWinding = new HashSet<MonsterState>(), _nowReeling = new HashSet<MonsterState>(), _nowFallen = new HashSet<MonsterState>();
        private float _walked, _subtitleLeft, _fade = 1f;
        private ulong _lastStepTick;
        private bool _suspended;
        private SpeechLine _currentLine;
        public float MusicVolume { get; private set; }
        public float VoiceVolume { get; private set; }
        public float EffectsVolume { get; private set; }
        public bool Muted { get; private set; }
        public bool ReducedEffects { get; private set; }
        public string Subtitle => _currentLine == SpeechLine.None ? "" :
            (_speaker == 0 ? "Ilyan" : _speaker == 1 ? "Mara" : _speaker == 2 ? "Dorn" : UiText.T("Jäger")) + ": " + UiText.T(NpcSpeech.Text(_currentLine));
        public int SpeakerId { get { return _speaker; } }
        public string LastEffectKey { get; private set; } = "";
        /// <summary>The last effect keys asked for, newest last (bounded); recorded even without the private clips.</summary>
        public IReadOnlyList<string> RequestedEffects => _requested;
        private readonly List<string> _requested = new List<string>();
        private const int RequestMemory = 24;
        public int FootstepCount { get; private set; }
        public int SpeechCount { get; private set; }
        /// <summary>Recorded sentences started on the figure voice, and the one now speaking (empty when silent).</summary>
        public int CharacterLinesStarted { get; private set; }
        public string CharacterClip { get { return _character != null && _character.clip != null ? _character.clip.name : ""; } }
        public bool CharacterSpeaking { get { return _character != null && (_character.clip != null || _characterLines.Count > 0); } }
        public bool HasMedia { get { return _library != null; } }

        public void Initialize(Transform hero, bool projectExteriorAudio = false)
        {
            _hero = hero;
            _projectExteriorAudio = projectExteriorAudio;
            _library = Resources.Load<AtmosphereLibrary>("AshenAtmosphere");
            if (_library != null) foreach (var entry in _library.Clips) if (entry.Clip != null) _clips[entry.Key] = entry.Clip;
            _musicA = Source("Music A", true, 0); _musicB = Source("Music B", true, 0);
            _ambience = Source("Region ambience", true, 0); _water = Source("Mill water", true, 1);
            _water.transform.position = MillWaterSource;
            _voice = Source("NPC speech", false, 0); _voice.priority = 32;
            _character = Source("Figure speech", false, 0); _character.priority = 32;
            for (int i = 0; i < _effects.Length; i++) _effects[i] = Source("World effect " + i, false, .65f);
            _cue = Source("Blow cue", false, .65f); _cue.priority = 64;
            MusicVolume = ReadVolume("music", .35f); VoiceVolume = ReadVolume("voice", .9f); EffectsVolume = ReadVolume("effects", .65f);
            Muted = PlayerPrefs.GetInt(PreferencePrefix + "mute", 0) != 0;
            ReducedEffects = PlayerPrefs.GetInt(PreferencePrefix + "reduced", 0) != 0;
            foreach (var source in _sources) source.mute = Muted;
            _musicA.volume = _musicB.volume = 0;
            _voice.volume = VoiceVolume; _ambience.volume = EffectsVolume * .27f; _water.volume = EffectsVolume * .3f;
            BuildParticles();
        }

        private static float ReadVolume(string key, float fallback)
        {
            float value = PlayerPrefs.GetFloat(PreferencePrefix + key, fallback);
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
        }

        private AudioSource Source(string name, bool loop, float spatial)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>(); source.playOnAwake = false; source.loop = loop;
            source.spatialBlend = spatial; source.dopplerLevel = 0; source.minDistance = 8; source.maxDistance = 38;
            source.rolloffMode = AudioRolloffMode.Linear; source.priority = 128; _sources.Add(source); return source;
        }

        private AudioClip Clip(string key) { _clips.TryGetValue(key, out var clip); return clip; }

        /// <summary>How many clips are numbered after a key (key0, key1, ...): recorded footsteps and sword sounds come in several takes.</summary>
        private int Variants(string prefix)
        {
            if (_variants.TryGetValue(prefix, out int count)) return count;
            while (_clips.ContainsKey(prefix + count)) count++;
            _variants[prefix] = count;
            return count;
        }

        private void Loop(AudioSource source, AudioClip clip)
        { source.Stop(); source.clip = clip; if (clip != null && !_suspended) source.Play(); }

        private AudioClip RegionScore(int act)
        {
            string key = act switch
            {
                2 => "Hearth",
                AtmosphereSurfaces.VillageRoom or AtmosphereSurfaces.RavenRefugeRoom => "Market",
                8 or 11 => "Grove",
                10 => "Quay",
                9 or 12 => "Limestone",
                _ => null
            };
            var clip = key == null ? null : Resources.Load<AudioClip>("ARE/Waybook/" + key);
            if (clip != null) return clip;
            bool underground = (act >= 5 && act <= 7) || act == 9 || act == 12 || act <= 1;
            return Clip(underground ? "music_crypt" : "music_road");
        }

        private bool _mansionInterior, _wildwoodEncounter;

        public void EnterRegion(int act)
        {
            _wildwoodEncounter = false;
            EnterRegion(act, false);
        }

        internal void SyncWildwoodRegion(bool underRoof)
        {
            int act = underRoof ? 11 : 8;
            if (!_wildwoodEncounter)
            {
                _wildwoodEncounter = true;
                EnterRegion(act, underRoof);
                return;
            }
            if (_mansionInterior == underRoof) return;
            // A door changes the surface and particles, not the current audio scene.
            _act = act;
            _mansionInterior = underRoof;
            RefreshRegionParticles();
        }

        private void EnterRegion(int act, bool mansionInterior)
        {
            if (act != 4) SetMillDisplay(Matrix4x4.identity);
            _mansionInterior = mansionInterior;
            _act = act; _walked = 0; _lastStepTick = 0; CancelSpeech(); StopCharacter();
            _winding.Clear(); _reeling.Clear(); _fallen.Clear();
            foreach (var source in _effects) source.Stop();
            // Exactly two music sources crossfade; rapid travel reuses the same bounded pair.
            var score = RegionScore(act);
            if (_musicA.clip != score)
            {
                var old = _musicA; _musicA = _musicB; _musicB = old; _fade = 0;
                _musicA.volume = 0;
                Loop(_musicA, score);
            }
            var ambience = Clip(act == 2 ? "ambient_village" : act == 4 ? "ambient_mill" : "ambient_wind");
            if (_ambience.clip != ambience) Loop(_ambience, ambience);
            Loop(_water, act == 4 ? Clip("water_mill") : null);
            RefreshRegionParticles();
        }

        private void RefreshRegionParticles()
        {
            _ash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ApplyRegionVisuals();
            ApplyParticleBudget();
        }

        public void AcceptedSpeech(SocialResult result)
        {
            if (!result.Accepted || result.Speech == SpeechLine.None || result.SpeakerId < 0) return;
            // A deliberate new conversation replaces old chatter; at most its two lines are queued.
            CancelSpeech(); _speaker = result.SpeakerId;
            _speech.Enqueue(new KeyValuePair<int, SpeechLine>(result.SpeakerId, result.Speech));
            if (result.FollowupSpeech != SpeechLine.None) _speech.Enqueue(new KeyValuePair<int, SpeechLine>(result.SpeakerId, result.FollowupSpeech));
            NextSpeech();
        }

        private void NextSpeech()
        {
            if (_suspended) return; // Keep the bounded queue; begin its audio and subtitle together on resume.
            if (_speech.Count == 0) { _speaker = -1; _currentLine = SpeechLine.None; return; }
            var next = _speech.Dequeue(); _speaker = next.Key; _currentLine = next.Value;
            _voice.clip = Clip("voice_" + _speaker + "_" + (int)next.Value);
            _subtitleLeft = _voice.clip != null ? _voice.clip.length + .3f : Mathf.Max(3f, Subtitle.Length / 13f);
            _voice.volume = VoiceVolume; _voice.mute = Muted;
            if (_voice.clip != null) { _voice.Play(); SpeechCount++; }
        }

        public void CancelSpeech()
        { _speech.Clear(); _voice.Stop(); _subtitleLeft = 0; _speaker = -1; _currentLine = SpeechLine.None; }

        /// <summary>Speak these recorded sentences in order, replacing whatever the figure was saying; none means silence.</summary>
        public void SpeakCharacter(IList<AudioClip> clips)
        {
            StopCharacter();
            if (clips == null || _character == null) return;
            foreach (var clip in clips) if (clip != null) _characterLines.Enqueue(clip);
            NextCharacterLine();
        }

        public void StopCharacter()
        {
            _characterLines.Clear(); _characterPause = 0;
            if (_character != null) { _character.Stop(); _character.clip = null; }
        }

        private void NextCharacterLine()
        {
            if (_suspended || _character == null) return;
            if (_characterLines.Count == 0) { _character.clip = null; return; }
            _character.clip = _characterLines.Dequeue();
            _character.volume = VoiceVolume; _character.mute = Muted;
            _character.Play(); CharacterLinesStarted++;
        }

        private bool _bellShelter;
        private BellState _observedBell;
        private ulong _observedBellPhase, _observedBellDay;
        private bool _courtBellBound;
        private CourtBellVisual _courtBellVisual;

        /// <summary>Bind the saved court state before scenery is shown; never replay a past toll on load or travel.</summary>
        public void BindCourtBell(ArenaSimulation game, CourtBellVisual visual)
        {
            _courtBellVisual = visual;
            _observedBell = game.Progression.Bell;
            _observedBellPhase = WorldSkyClock.CurrentPhaseTicks(game);
            _observedBellDay = WorldSkyClock.CurrentDay(game);
            _courtBellBound = true;
            _bellShelter = game.BellSheltersHero;
            if (_courtBellVisual != null) _courtBellVisual.Project(_observedBell);
        }

        private void ObserveCourtBell(ArenaSimulation game)
        {
            if (!_courtBellBound) { BindCourtBell(game, null); return; }
            BellState bell = game.Progression.Bell;
            ulong phase = WorldSkyClock.CurrentPhaseTicks(game), day = WorldSkyClock.CurrentDay(game);
            // The existing sky clock starts at noon. Its half-orbit marks midnight, even in permanent night.
            bool restored = _observedBell != BellState.Ringing && bell == BellState.Ringing;
            bool midnight = phase == WorldSkyClock.TicksPerDay / 2 &&
                (phase != _observedBellPhase || day != _observedBellDay);
            bool changed = _observedBell != bell;
            _observedBell = bell; _observedBellPhase = phase; _observedBellDay = day;
            if (_courtBellVisual != null && changed) _courtBellVisual.Project(bell);
            if (!game.InCourt || game.GameOver || bell != BellState.Ringing || (!restored && !midnight) || _suspended) return;
            // A shared bounded world-effect voice, never a new sound source or a new saved clock.
            Effect("court_bell", CoreSoundPoint(game, new Vector3(-6f, 6f, 61.23f)), .85f);
            if (_courtBellVisual != null) _courtBellVisual.Toll();
        }

        public void ObserveTick(ArenaSimulation game, long oldX, long oldZ, int oldHealth)
        {
            ObserveCourtBell(game);
            if (_bellShelter != game.BellSheltersHero)
            {
                _bellShelter = game.BellSheltersHero;
                if (_ash != null && _dust != null) RefreshRegionParticles();
            }
            if (game.GameOver) { CancelSpeech(); StopCharacter(); return; }
            if (_speaker >= 0 && _speaker < 3)
            {
                var npc = game.Npcs.Find(n => n.Id == _speaker);
                long dx = npc == null ? 100000 : npc.Xmm - game.PlayerXmm, dz = npc == null ? 0 : npc.Zmm - game.PlayerZmm;
                if (npc == null || npc.Memory.Health <= 0 || dx * dx + dz * dz > 100000000) CancelSpeech();
            }
            else if (_speaker == 3)
            {
                long dx = HunterEncounter.HunterX - game.PlayerXmm, dz = HunterEncounter.HunterZ - game.PlayerZmm;
                if (game.Progression.EntryAct != 3 || game.Progression.Road.HunterHealth <= 0 || dx * dx + dz * dz > 100000000) CancelSpeech();
            }
            if (game.PlayerHealth < oldHealth) Effect("hurt", CoreSoundPoint(game, Position(game)), .7f);
            long movedX = game.PlayerXmm - oldX, movedZ = game.PlayerZmm - oldZ;
            float distance = Mathf.Sqrt((float)(movedX * movedX + movedZ * movedZ)) / 1000f;
            if (distance > 2f) { _walked = 0; return; } // Teleports/dashes do not become a burst of walking sounds.
            if (distance <= .001f) return;
            _walked += distance;
            if (_walked >= 1.45f && game.CurrentTick - _lastStepTick >= 2)
            {
                _walked %= 1.45f; _lastStepTick = game.CurrentTick;
                string surface = AtmosphereSurfaces.At(_act, game.PlayerXmm, game.PlayerZmm).ToString().ToLowerInvariant();
                // Every recorded take of the surface is used in turn (Footsteps - Essentials, owner 2026-11-26).
                int takes = Variants("step_" + surface + "_");
                if (takes > 0) Effect("step_" + surface + "_" + (_stepVariant++ % takes), CoreSoundPoint(game, Position(game)), .7f);
                FootstepCount++;
            }
        }

        // The ambience root is not moved by the exterior chart. Capture only
        // new Core-derived sound positions in their source chart; already playing
        // voices and effects supplied in world space keep their world location.
        private Vector3 CoreSoundPoint(ArenaSimulation game, Vector3 native) =>
            _projectExteriorAudio ? ArenaRuntime.DisplayExteriorImpactPoint(game, native) : native;

        private static Vector3 Position(ArenaSimulation game) => Position(game,game.PlayerXmm,game.PlayerZmm,.4f);
        private static Vector3 Position(ArenaSimulation game, long x, long z, float offset)
        {
            float ground = game.InJourney ? game.JourneyGeometry.HeightMm(x,z) * .001f :
                game.InForest ? game.Progression.Woodland.Layout.HeightMm(x,z) * .001f : 0f;
            return new Vector3(x / 1000f,ground+offset,z / 1000f);
        }

        public void Skill(SkillResult result, int slot, ArenaSimulation game)
        {
            if (!result.Activated || _suspended) return;
            var weapon = game?.Progression?.Equipment?.Weapon?.Definition;
            Effect(slot <= 1 ? Take(SwingSound(weapon, slot), "swing") : "spell", CoreSoundPoint(game, Position(game)), .8f);
            if (result.Hits > 0) ContactSound(result, game, weapon);
        }

        /// <summary>Combat v2: the swing was heard at the windup; on the impact tick only the hit sounds.</summary>
        public void Impact(SkillResult result, ArenaSimulation game)
        {
            if (!result.Activated || _suspended || result.Hits <= 0) return;
            ContactSound(result, game, game?.Progression?.Equipment?.Weapon?.Definition);
        }

        private void ContactSound(SkillResult result, ArenaSimulation game, WeaponDefinition weapon)
        {
            var target = FirstHit(result, game);
            Vector3 point = target == null ? Position(game) : Position(game,target.Xmm,target.Zmm,.9f);
            Effect(Take(ImpactSound(weapon, target), "impact"), CoreSoundPoint(game, point), .8f);
            // Preserve the atmosphere pool's pause/resume contract, with a small secondary accent.
            if (_sparks == null) return;
            int count = ReducedEffects ? 1 : 3;
            if (_deferExteriorHitMotes)
            {
                // Capture the source chart; the next region may own the final scene transform.
                if (_pendingHitMotes.Count < 30)
                    _pendingHitMotes.Add((ArenaRuntime.DisplayExteriorImpactPoint(game, point), count));
                return;
            }
            EmitHitMotes(point, count);
        }

        private void EmitHitMotes(Vector3 point, int count)
        {
            if (_sparks == null) return;
            _sparks.transform.position = point;
            _sparks.Emit(count);
        }

        internal void BeginExteriorHitFrame(bool defer)
        {
            _deferExteriorHitMotes = defer;
            _pendingHitMotes.Clear();
        }

        internal void FlushExteriorHitFrame()
        {
            _deferExteriorHitMotes = false;
            if (!_suspended)
                foreach (var hit in _pendingHitMotes) EmitHitMotes(hit.point, hit.count);
            _pendingHitMotes.Clear();
        }

        /// <summary>
        /// Combat sounds of one Core tick (weapon pack "Sword Sound Effects - Combat &amp; Foley", owner 2026-12-17). Revision 8
        /// is played by rolling late through an announced blow, so its start is heard (a blade drawn up), once per blow and
        /// only when it is aimed at the hero; then the hero's answers: the roll, a block on the shield or the blade, a guard
        /// broken by the blow, a blow rolled through; and every broken stance (a glancing blade) and fall (a dropped weapon).
        /// Reads the Core only.
        /// </summary>
        public void ObserveCombat(ArenaSimulation game, CombatSnapshot before)
        {
            // Runs while suspended too, so the creature sets stay current; Effect and Cue drop the sound themselves.
            if (game == null || !game.CombatV2 || game.GameOver) return;
            Vector3 hero = Position(game);
            // The runtime accepts a roll before its snapshot; the roll's first step is its one tick 1 (review 2026-12-17).
            if (game.ActionKind == CombatActionKind.Dodge && game.ActionTick == 1) Effect(Take("roll_"), CoreSoundPoint(game, hero), .55f);
            if (game.DodgedAttacks > before.Dodged) Effect(Take("swing_heavy_"), CoreSoundPoint(game, hero), .7f);
            if (game.BlockedAttacks > before.Blocked)
                Effect(Take(game.Progression.Equipment.Shield != null ? "hit_shield_" : "block_weapon_"), CoreSoundPoint(game, hero), .8f);
            if (game.GuardBreaks > before.Broken) Effect(Take("clash_heavy_"), CoreSoundPoint(game, hero), .85f);

            // Only the region's own creatures: the road bear is among them in its region, the Rattler in its den.
            MonsterState cue = null, reel = null, fall = null;
            long cueAt = HearingMm * HearingMm, reelAt = cueAt, fallAt = cueAt;
            _nowWinding.Clear(); _nowReeling.Clear(); _nowFallen.Clear();
            foreach (var creature in game.Monsters)
            {
                if (creature == null || creature.IsDead) continue;
                long dx = creature.Xmm - game.PlayerXmm, dz = creature.Zmm - game.PlayerZmm, distance = dx * dx + dz * dz;
                if (creature.BossWindupTicks > 0 && AimedAtHero(game, creature))
                {
                    _nowWinding.Add(creature);
                    if (!_winding.Contains(creature) && distance <= cueAt) { cueAt = distance; cue = creature; }
                }
                if (creature.Staggered)
                {
                    _nowReeling.Add(creature);
                    if (!_reeling.Contains(creature) && distance <= reelAt) { reelAt = distance; reel = creature; }
                }
                if (creature.KnockedDown)
                {
                    _nowFallen.Add(creature);
                    if (!_fallen.Contains(creature) && distance <= fallAt) { fallAt = distance; fall = creature; }
                }
            }
            (_winding, _nowWinding) = (_nowWinding, _winding);
            (_reeling, _nowReeling) = (_nowReeling, _reeling);
            (_fallen, _nowFallen) = (_nowFallen, _fallen);
            // At most one glance and one fall per tick, the nearest; the cue on its own source, so no burst can steal it.
            if (reel != null) Effect(Take("deflect_"), CoreSoundPoint(game, At(game, reel)), .75f);
            if (fall != null) Effect(Take("drop_"), CoreSoundPoint(game, At(game, fall)), .8f);
            if (cue != null) Cue(Take("windup_"), CoreSoundPoint(game, At(game, cue)), .9f);
        }

        /// <summary>Announced blows farther than this from the hero are not his cue.</summary>
        public const long HearingMm = 20000;

        /// <summary>
        /// Whether an announced blow is aimed at the hero: not at the companion; the road bear only while it swipes at the
        /// player (not at the hunter); the Rattler only when the point it strikes lies within its reach of the hero.
        /// </summary>
        public static bool AimedAtHero(ArenaSimulation game, MonsterState creature)
        {
            if (creature.WindupAtCompanion) return false;
            if (ReferenceEquals(creature, game.Progression.Road.Bear)) return game.Progression.Road.StrikePlayer;
            var rattler = game.Progression.Rattler;
            if (ReferenceEquals(creature, rattler.Creature))
            {
                long dx = game.PlayerXmm - rattler.StrikeX, dz = game.PlayerZmm - rattler.StrikeZ;
                return dx * dx + dz * dz <= RattlerEncounter.StrikeRadius * RattlerEncounter.StrikeRadius;
            }
            return true;
        }

        /// <summary>The blow cue plays on its own source, above the effects, and is recorded like every effect.</summary>
        private void Cue(string key, Vector3 position, float volume)
        {
            if (_suspended || _cue == null) return;
            _requested.Add(key); if (_requested.Count > RequestMemory) _requested.RemoveAt(0);
            var clip = Clip(key); if (clip == null) return;
            _cue.Stop(); _cue.transform.position = position; _cue.clip = clip;
            _cue.volume = volume * EffectsVolume; _cue.mute = Muted; _cue.Play();
            LastEffectKey = key;
        }

        private Vector3 At(ArenaSimulation game, MonsterState creature)
        {
            Vector3 hero = Position(game);
            return new Vector3(creature.Xmm / 1000f, hero.y, creature.Zmm / 1000f);
        }

        /// <summary>The next take of a numbered sound (prefix0, prefix1, ...); without recorded takes the fallback, else take 0.</summary>
        private string Take(string prefix, string fallback = null)
        {
            if (!prefix.EndsWith("_", System.StringComparison.Ordinal)) return prefix;
            int takes = Variants(prefix);
            if (takes == 0) return fallback ?? prefix + "0";
            _takes.TryGetValue(prefix, out int next); _takes[prefix] = next + 1;
            return prefix + (next % takes);
        }

        /// <summary>
        /// The swing of a weapon: bare hands, staves and bows keep the existing swing; swords keep their own pack (owner
        /// 2026-11-26) and slash on the heavy strike; every other weapon swings by its weight (owner's weapon pack,
        /// 2026-12-17): daggers light, one-handed weapons and spears medium, two-handed axes and maces and every heavy
        /// strike heavy.
        /// </summary>
        public static string SwingSound(WeaponDefinition weapon, int slot)
        {
            if (weapon == null || weapon.Family == WeaponFamily.Staff || weapon.Family == WeaponFamily.Bow) return "swing";
            if (weapon.Family == WeaponFamily.Sword) return slot == 1 ? "slash_heavy_" : "swing_sword_";
            if (slot == 1) return "swing_heavy_";
            if (weapon.Family == WeaponFamily.Dagger) return "swing_light_";
            if (weapon.TwoHanded && (weapon.Family == WeaponFamily.Axe || weapon.Family == WeaponFamily.Mace)) return "swing_heavy_";
            return "swing_medium_";
        }

        /// <summary>The hit of a weapon on a creature: swords keep their hit; other melee weapons strike flesh or armour.</summary>
        public static string ImpactSound(WeaponDefinition weapon, MonsterState target)
        {
            if (weapon == null || weapon.Family == WeaponFamily.Staff || weapon.Family == WeaponFamily.Bow) return "impact";
            if (weapon.Family == WeaponFamily.Sword) return "impact_sword_";
            return Armored(target) ? "hit_armor_" : "hit_flesh_";
        }

        /// <summary>Knights, the crypt bosses, the ember warden and shield bearers wear metal.</summary>
        public static bool Armored(MonsterState creature) =>
            creature != null && (creature.Kind == 1 || creature.Kind == 2 || creature.Kind == 3 || creature.Role == MonsterRole.Shield);

        private static MonsterState FirstHit(SkillResult result, ArenaSimulation game)
        {
            if (result.HitMonsterIds.Count == 0) return null;
            int id = result.HitMonsterIds[0];
            return game.Monsters.Find(m => m.Id == id);
        }

        // The Wildwood owner already accepted these fixed-tick events. This is projection only,
        // using the same pooled installed combat sounds as the other regions.
        internal void WildwoodCombat(WildwoodCombatEvent events,WeaponDefinition weapon,Vector3 hero,Vector3 target,int kind,Vector3 attacker,bool newWindup)
        {
            if(newWindup) Cue(Take("windup_","swing"),attacker,.9f);
            if((events&WildwoodCombatEvent.Swing)!=0)Effect(Take(SwingSound(weapon,0),"swing"),hero,.8f);
            if((events&WildwoodCombatEvent.Dodge)!=0)Effect(Take("roll_","swing"),hero,.55f);
            if((events&WildwoodCombatEvent.HurtGuard)!=0)
            {
                Effect(Take(ImpactSound(weapon,new MonsterState{Kind=kind}),"impact"),target,.8f);
                if(_sparks!=null){_sparks.transform.position=target;_sparks.Emit(ReducedEffects?3:9);}
            }
            if((events&WildwoodCombatEvent.HurtHero)!=0)
            {
                Effect("hurt",hero,.75f);
                if(_sparks!=null){_sparks.transform.position=hero;_sparks.Emit(ReducedEffects?2:6);}
            }
            if((events&WildwoodCombatEvent.Reward)!=0)Effect(Take("drop_","impact"),target,.7f);
        }

        public void Effect(string key, Vector3 position, float volume)
        {
            if (_suspended) return; // Transient world effects are dropped while the app is inactive.
            _requested.Add(key); if (_requested.Count > RequestMemory) _requested.RemoveAt(0);
            var clip = Clip(key); if (clip == null) return;
            // Preserve a playing bell only. All other effects keep the existing round-robin reuse policy.
            var toll = Clip("court_bell");
            int index = _effectIndex, scanned = 0;
            while (scanned < EffectVoices && toll != null && _effects[index].clip == toll && _effects[index].isPlaying)
            { index = (index + 1) % EffectVoices; scanned++; }
            if (scanned == EffectVoices) return;
            _effectIndex = (index + 1) % EffectVoices;
            _effectGains[index] = volume; var source = _effects[index]; source.Stop(); source.transform.position = position;
            source.clip = clip; source.volume = volume * EffectsVolume; source.mute = Muted || _suspended; source.Play();
            LastEffectKey = key;
        }

        public void SetPreferences(float music, float voice, float effects, bool muted, bool reduced)
        {
            MusicVolume = Mathf.Clamp01(music); VoiceVolume = Mathf.Clamp01(voice); EffectsVolume = Mathf.Clamp01(effects);
            Muted = muted; ReducedEffects = reduced;
            PlayerPrefs.SetFloat(PreferencePrefix + "music", MusicVolume); PlayerPrefs.SetFloat(PreferencePrefix + "voice", VoiceVolume);
            PlayerPrefs.SetFloat(PreferencePrefix + "effects", EffectsVolume); PlayerPrefs.SetInt(PreferencePrefix + "mute", muted ? 1 : 0);
            PlayerPrefs.SetInt(PreferencePrefix + "reduced", reduced ? 1 : 0); PlayerPrefs.Save(); ApplyParticleBudget();
        }

        private void Update()
        {
            if (_musicA == null || _suspended) return;
            _fade = Mathf.Min(1, _fade + Time.unscaledDeltaTime / 1.5f);
            float duck = MusicDuck(_subtitleLeft > 0, CharacterSpeaking, VoiceVolume);
            _musicA.volume = MusicVolume * duck * _fade; _musicB.volume = MusicVolume * duck * (1 - _fade);
            if (_fade >= 1 && _musicB.isPlaying) _musicB.Stop();
            _voice.volume = VoiceVolume; _ambience.volume = EffectsVolume * .27f; _water.volume = EffectsVolume * .3f;
            for (int i = 0; i < _effects.Length; i++) _effects[i].volume = EffectsVolume * _effectGains[i];
            foreach (var source in _sources) source.mute = Muted;
            if (_subtitleLeft > 0) { _subtitleLeft -= Time.unscaledDeltaTime; if (_subtitleLeft <= 0) NextSpeech(); }
            // A page handed over while the app was suspended starts now instead of waiting for good.
            if (_character.clip == null && _characterLines.Count > 0) NextCharacterLine();
            else if (_character.clip != null && !_character.isPlaying)
            {
                // A sentence ended: a short breath, then the next one of the page.
                _characterPause += Time.unscaledDeltaTime;
                if (_characterLines.Count == 0) _character.clip = null;
                else if (_characterPause >= SentencePause) { _characterPause = 0; NextCharacterLine(); }
            }
            _character.volume = VoiceVolume;
            if (_hero != null)
            {
                _ash.transform.position = _hero.position + Vector3.up * AshEmitterHeight;
                if (_act != 4) _dust.transform.position = _hero.position + Vector3.down * _mistDrop;
            }
        }

        /// <summary>The music's share while someone speaks.</summary>
        public static float MusicDuck(bool subtitle, bool characterSpeaking, float voiceVolume) { return subtitle || (characterSpeaking && voiceVolume > 0f) ? .3f : 1f; }

        public void Suspend(bool suspended)
        {
            _suspended = suspended;
            foreach (var source in _sources) if (suspended) source.Pause(); else source.UnPause();
            if (suspended) { _ash.Pause(); _dust.Pause(); _sparks.Pause(); }
            else
            {
                ApplyRegionVisuals();
                _sparks.Play();
                // Region changes may have selected new loops while suspended.
                ResumeLoop(_musicA); ResumeLoop(_ambience); ResumeLoop(_water);
                if (_fade < 1f) ResumeLoop(_musicB);
                if (_currentLine == SpeechLine.None) NextSpeech();
            }
        }

        private static void ResumeLoop(AudioSource source)
        { if (source.clip != null && !source.isPlaying) source.Play(); }

        private void BuildParticles()
        {
            _particleTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
            { float a = Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 7.5f); _particleTexture.SetPixel(x, y, new Color(1, 1, 1, a * a)); }
            _particleTexture.Apply();
            _regionGlow = new MaterialPropertyBlock();
            _particleMaterial = new Material(Shader.Find("AshenCrypt/Atmosphere"));
            _particleMaterial.mainTexture = _particleTexture;
            _ash = Particles("Falling ash", 160, 18, .075f, new Color(.74f, .70f, .60f, .5f), new Vector3(20, 1, 20), 8);
            var velocity = _ash.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = .3f; velocity.y = -.75f; velocity.z = .08f;
            Breathe(_ash, .12f, .75f); Drift(_ash, .22f, .35f);
            _dust = Particles("Low crypt mist", 24, 2, 2.3f, new Color(.42f, .55f, .6f, .055f), new Vector3(18, .3f, 18), 10);
            Breathe(_dust, .3f, .6f); Drift(_dust, .1f, .12f);
            var mistMain = _dust.main; mistMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var mistGrow = _dust.sizeOverLifetime; mistGrow.enabled = true;
            mistGrow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .7f, 1f, 1.25f));
            _sparks = Particles("Confirmed hit motes", 30, 0, .09f, new Color(.9f, .63f, .3f, .6f), Vector3.one * .3f, .35f);
            var main = _sparks.main; main.startSpeed = 2.5f;
            Breathe(_sparks, 0f, .35f);
            ApplyParticleGlow(_sparks, .32f);
            _sparks.Play();
        }

        /// <summary>A burst-only world-space particle system with the shared atmosphere material; emitted by presentation code.</summary>
        public ParticleSystem CreateEffect(string name, int limit, float size, Color color, float lifetime)
        {
            var effect = Particles(name, limit, 0f, size, color, Vector3.one * .2f, lifetime);
            effect.Play();
            return effect;
        }

        private ParticleSystem Particles(string name, int limit, float rate, float size, Color color, Vector3 area, float lifetime)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); var p = go.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main; main.maxParticles = limit; main.startLifetime = lifetime; main.startSpeed = 0;
            main.startSize = size; main.startColor = color; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false;
            var shape = p.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = area;
            var emission = p.emission; emission.rateOverTime = rate;
            var renderer = p.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = _particleMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; renderer.receiveShadows = false;
            return p;
        }

        /// <summary>Particles fade in and out instead of popping; the gradient is built once, never per frame.</summary>
        private static void Breathe(ParticleSystem particles, float fadeIn, float fadeOutFrom)
        {
            var fade = particles.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                fadeIn <= 0f
                    ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, fadeOutFrom), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(1f, fadeOutFrom), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        /// <summary>Cheap single-octave turbulence so ash flutters and mist curls instead of sliding on rails.</summary>
        private static void Drift(ParticleSystem particles, float strength, float frequency)
        {
            var noise = particles.noise; noise.enabled = true; noise.quality = ParticleSystemNoiseQuality.Low;
            noise.octaveCount = 1; noise.strength = strength; noise.frequency = frequency; noise.scrollSpeed = .15f; noise.damping = true;
        }

        // Three existing emitters are reused across all chapters. No new world clock,
        // scene authority, material instance, renderer pass, or per-frame allocation.
        private void ApplyParticleGlow(ParticleSystem particles, float glow)
        {
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.GetPropertyBlock(_regionGlow);
            _regionGlow.SetFloat("_Glow", Mathf.Clamp01(glow));
            renderer.SetPropertyBlock(_regionGlow);
        }

        // Change just the texture on the existing renderer. Keep emission limits, glow and simulation untouched.
        private void SelectParticleMask(ParticleSystem system, string mask)
        {
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            var texture = mask == null ? null : Resources.Load<Texture2D>("ARE/Waybook/" + mask);
            renderer.GetPropertyBlock(_regionGlow);
            _regionGlow.SetTexture("_MainTex", texture != null ? texture : _particleTexture);
            renderer.SetPropertyBlock(_regionGlow);
        }

        internal void SetMillDisplay(Matrix4x4 frame)
        {
            if (_millDisplay == frame) return;
            _millDisplay = frame;
            if (_act == 4) PlaceMillWater();
        }

        private void PlaceMillWater()
        {
            if (_water != null) _water.transform.position = _millDisplay.MultiplyPoint3x4(MillWaterSource);
            if (_dust != null) _dust.transform.position = _millDisplay.MultiplyPoint3x4(RefugeScenery.WheelSplash);
        }

        private void ApplyRegionVisuals()
        {
            if (_ash == null || _dust == null) return;
            bool forest = _act == 8 || _act == 11;
            bool mill = _act == 4;
            bool rift = _act == 12;
            bool crypt = _act <= 1 || (_act >= 5 && _act <= 7) || _act == 9;
            // Village, ash road and mill lie under open sky: there the ash falls like snow (owner direction 2026-11-20:
            // an ash world with ash snow and glowing embers). The far view stays clear; the owner's Dark-Souls brief of
            // 2026-11-24 adds fog that lies on the ground of the village and the road: wide, cold banks at knee height.
            bool snow = _act >= 2 && _act <= 4;
            bool groundFog = _act == 2 || _act == 3 || _act == 8;
            bool showAsh = !_bellShelter && (snow || forest || _act == 10 || rift);
            bool showMist = (forest && !_mansionInterior) || mill || crypt || groundFog;

            var ash = _ash.main;
            ash.startColor = rift ? new Color(.98f, .34f, .10f, .66f)
                : forest ? new Color(.68f, .67f, .55f, .33f)
                : snow ? new Color(.93f, .93f, .95f, mill ? .60f : .80f)
                : new Color(.74f, .70f, .60f, .50f);
            float ashSize = rift ? .11f : forest ? .065f : snow ? .12f : .075f;
            // Flakes gather around the hero instead of thinning out over a wide field: same particle budget, more snow in view.
            var cloud = _ash.shape; cloud.scale = snow ? new Vector3(15f, 1f, 15f) : new Vector3(20f, 1f, 20f);
            // Snow is already falling when the hero arrives; without this the air stays empty for the first seconds.
            if (!_ash.isPlaying) ash.prewarm = snow;
            ash.startSize = new ParticleSystem.MinMaxCurve(ashSize * .55f, ashSize * 1.3f);
            var flutter = _ash.noise; flutter.strength = rift ? .55f : snow ? .32f : .22f;
            var cool = _ash.sizeOverLifetime; cool.enabled = rift;
            if (rift) cool.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .25f));
            var velocity = _ash.velocityOverLifetime;
            velocity.y = rift ? .65f : snow ? -.6f : -.75f;

            var mist = _dust.main;
            // The same bounded world-space emitter follows the hero everywhere except the wheel.
            var source = _dust.shape;
            source.scale = mill ? new Vector3(1.2f, .12f, 2f) : new Vector3(18f, .3f, 18f);
            mist.startLifetime = mill ? 1.65f : 10f;
            var spray = _dust.velocityOverLifetime;
            spray.enabled = mill;
            if (mill)
            {
                PlaceMillWater();
                spray.space = ParticleSystemSimulationSpace.World;
                spray.x = -.3f; spray.y = .34f; spray.z = -.26f;
            }
            mist.startColor = forest ? new Color(.30f, .54f, .46f, .075f)
                : mill ? new Color(.60f, .78f, .88f, .22f)
                : groundFog ? new Color(.62f, .68f, .78f, .26f)
                : new Color(.42f, .55f, .60f, .055f);
            float mistSize = forest ? 2.8f : mill ? .72f : groundFog ? 5.2f : 2.3f;
            // Ground fog lies in wide, low banks that keep level; every other mist is a round, turning puff.
            mist.startSize3D = groundFog;
            if (groundFog)
            {
                mist.startSizeX = new ParticleSystem.MinMaxCurve(mistSize * .8f, mistSize * 1.25f);
                mist.startSizeY = new ParticleSystem.MinMaxCurve(mistSize * .22f, mistSize * .34f);
                mist.startSizeZ = 1f;
            }
            else mist.startSize = new ParticleSystem.MinMaxCurve(mistSize * .8f, mistSize * 1.25f);
            mist.startRotation = groundFog ? new ParticleSystem.MinMaxCurve(-.08f, .08f) : new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            _mistDrop = groundFog ? .75f : 0f;
            if (!mill && _hero != null) _dust.transform.position = _hero.position - Vector3.up * _mistDrop;
            SelectParticleMask(_ash, rift ? "Ember" : forest ? "Leaves" : null);
            SelectParticleMask(_dust, mill ? "Mill" : crypt ? "Cave" : groundFog || forest ? "Mist" : null);
            ApplyParticleGlow(_ash, rift ? .86f : 0f);
            ApplyParticleGlow(_dust, forest ? .07f : 0f);

            if (_suspended) return;
            if (showAsh) _ash.Play(); else _ash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (showMist) _dust.Play(); else _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        /// <summary>Falling ash starts above the hero; rising rift embers start at the ground so they cross the view.</summary>
        public float AshEmitterHeight { get { return _act == 12 ? .35f : 5f; } }

        private void ApplyParticleBudget()
        {
            if (_ash == null) return;
            bool forest = _act == 8 || _act == 11;
            bool mill = _act == 4;
            bool rift = _act == 12;
            var ash = _ash.main; ash.maxParticles = ReducedEffects ? 40 : 160;
            // Eight seconds of life: 19 flakes a second stay inside the budget of 160.
            float ashRate = rift ? 13f : forest ? 5f : mill ? 14f : _act == 2 ? 17f : 19f;
            var rate = _ash.emission; rate.rateOverTime = ReducedEffects ? ashRate * (2f / 9f) : ashRate;
            var dust = _dust.main; dust.maxParticles = ReducedEffects ? 6 : 24;
            // Ten seconds of life: the village's ground fog keeps the whole budget of 24 banks in the air.
            float mistRate = forest ? 1.6f : mill ? 12f : _act == 2 || _act == 3 ? 2.4f : 2f;
            var drift = _dust.emission; drift.rateOverTime = ReducedEffects ? mistRate * .25f : mistRate;
        }

        private void OnDisable() { if (_musicA != null) Suspend(true); }
        private void OnEnable() { if (_musicA != null) Suspend(false); }
        private void OnDestroy() { if (_particleMaterial != null) Destroy(_particleMaterial); if (_particleTexture != null) Destroy(_particleTexture); }
    }


    /// <summary>What the presentation keeps of the hero's combat state from before a Core step, to hear what it changed.</summary>
    public struct CombatSnapshot
    {
        public int Health, Blocked, Dodged, Broken;
        public bool Guard;

        public static CombatSnapshot Of(ArenaSimulation game) => new CombatSnapshot
        {
            Health = game.PlayerHealth, Blocked = game.BlockedAttacks, Dodged = game.DodgedAttacks, Broken = game.GuardBreaks,
            Guard = game.GuardRaised,
        };
    }
}
