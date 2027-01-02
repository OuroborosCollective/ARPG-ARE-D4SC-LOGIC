using AreArpg.Core;

namespace AreArpg.UnityClient
{
    internal enum MeleeForm { None, Sword, SwordShield, GreatAxe, Greatsword }

    /// <summary>A queued tap carries the original explicit/free intention, never a later selection.</summary>
    public readonly struct PendingSkillIntent
    {
        public readonly int Slot;
        private readonly CombatInputTarget? _target;
        public bool IsExplicit => _target.HasValue;
        public PendingSkillIntent(int slot) { Slot = slot; _target = null; }
        private PendingSkillIntent(int slot, CombatInputTarget target) { Slot = slot; _target = target; }
        // Existing free commands remain free; there is deliberately no reverse conversion to an integer.
        public static implicit operator PendingSkillIntent(int slot) => new PendingSkillIntent(slot);

        internal static bool TryExplicit(ArenaSimulation world, int slot, int id, out PendingSkillIntent intent)
        {
            intent = default;
            return world.TryCaptureCombatTarget(id, out var target) && TryExplicit(world, slot, target, out intent);
        }

        internal static bool TryExplicit(ArenaSimulation world, int slot, CombatInputTarget target, out PendingSkillIntent intent)
        {
            intent = default;
            if ((slot != 0 && slot != 1) || !world.IsCapturedCombatTargetCurrent(target)) return false;
            intent = new PendingSkillIntent(slot, target);
            return true;
        }

        internal bool IsCurrent(ArenaSimulation world) => !_target.HasValue || world.IsCapturedCombatTargetCurrent(_target.Value);
        internal bool SameAs(PendingSkillIntent other) => Slot == other.Slot && IsExplicit == other.IsExplicit &&
            (!_target.HasValue || _target.Value.SameAs(other._target.Value));
        internal SkillResult Activate(ArenaSimulation world) => _target.HasValue
            ? world.ActivateCapturedSkill(Slot, _target.Value) : world.ActivateSkill(Slot);
    }

    // The displayed selection is presentation-owned. Freeze it for a whole input frame, so two
    // fingers cannot change an attack's meaning by arriving in a different enumeration order.
    internal sealed class CombatTargetSelection
    {
        internal CombatInputTarget? Current { get; private set; }
        private CombatInputTarget? _frame;
        private bool _frameBlocked;
        internal void BeginFrame() { _frame = Current; _frameBlocked = false; }
        internal void Clear() { Current = _frame = null; _frameBlocked = false; }
        internal void LoseDisplay()
        {
            // A tap in the frame that loses the displayed lock is still not a free attack.
            if (_frame.HasValue) _frameBlocked = true;
            Current = null;
        }
        internal void Invalidate(ArenaSimulation world, long radiusMm)
        {
            if (Current.HasValue && !world.IsCapturedCombatTargetSelectable(Current.Value, radiusMm)) LoseDisplay();
        }
        internal bool Toggle(ArenaSimulation world, CombatInputTarget target, long radiusMm)
        {
            if (!world.IsCapturedCombatTargetSelectable(target, radiusMm)) return false;
            Current = Current.HasValue && Current.Value.SameAs(target) ? (CombatInputTarget?)null : target;
            return true;
        }
        internal bool TryIntent(ArenaSimulation world, int slot, out PendingSkillIntent intent)
        {
            if (_frame.HasValue && (slot == 0 || slot == 1))
            {
                intent = default;
                return !_frameBlocked && PendingSkillIntent.TryExplicit(world, slot, _frame.Value, out intent);
            }
            intent = new PendingSkillIntent(slot);
            return true;
        }
    }

    // Quantized presentation ranks only; Core never depends on screen-space floating point.
    internal readonly struct CombatTapRank
    {
        internal readonly int DepthMm, AngleBucket, Id;
        internal CombatTapRank(int depthMm, int angleBucket, int id) { DepthMm = depthMm; AngleBucket = angleBucket; Id = id; }
        internal bool Before(CombatTapRank other) => DepthMm < other.DepthMm || DepthMm == other.DepthMm &&
            (AngleBucket < other.AngleBucket || AngleBucket == other.AngleBucket && Id < other.Id);
    }

    // Rank the rendered candidates before checking the live roster. A stale foreground visual
    // must block the tap; dropping it before ranking would substitute a different actor behind it.
    internal struct CombatTapChoice
    {
        private bool _found;
        private CombatTapRank _best;
        private MonsterState _projected;
        internal void Consider(CombatTapRank rank, MonsterState projected)
        {
            if (!_found || rank.Before(_best)) { _found = true; _best = rank; _projected = projected; }
        }
        internal bool TryCapture(ArenaSimulation world, long radiusMm, out CombatInputTarget target)
        {
            target = default;
            if (!_found || !world.TryCaptureCombatTarget(_best.Id, out var capture) ||
                !capture.MatchesActor(_projected) || !world.IsCapturedCombatTargetSelectable(capture, radiusMm)) return false;
            target = capture;
            return true;
        }
    }

    // Transient player input, like the touch queue. Only Core can spend resources or start a strike.
    internal sealed class StandingMeleeChain
    {
        // Five 100-ms ticks keep a deliberate follow-up connected after the strike ends.
        internal const int HoldTicks = 5;
        private ArenaSimulation _world;
        private WeaponItem _weapon, _shield;
        private ulong _sequence, _expires;
        private int _slot = -1, _stage = -1;
        private PendingSkillIntent _acceptedIntent;
        private PendingSkillIntent? _buffer;
        // Owner 2026-12-12 (#324): the stick only steers the strokes. Walking this far between two strokes ends the chain.
        internal const long WalkOffMm = 1000;
        private bool _resting;
        private long _restXmm, _restZmm;

        internal static MeleeForm Form(WeaponEquipment gear)
        {
            var w = gear.Weapon?.Definition;
            // The starting hand is represented by the visible starter sword.
            if (w == null || (w.Family == WeaponFamily.Sword && !w.TwoHanded))
                return gear.Shield == null ? MeleeForm.Sword : MeleeForm.SwordShield;
            if (w.Family == WeaponFamily.Sword && w.TwoHanded) return MeleeForm.Greatsword;
            return w.Family == WeaponFamily.Axe && w.TwoHanded ? MeleeForm.GreatAxe : MeleeForm.None;
        }

        private static int StrokeCount(WeaponEquipment gear, int slot)
        {
            var form = Form(gear);
            if (form == MeleeForm.Sword || form == MeleeForm.Greatsword) return 4;
            if (form == MeleeForm.SwordShield || form == MeleeForm.GreatAxe) return 3;
            // Imported primary clips have their own four strokes, without a legacy IK form.
            // Their heavy attack keeps its fourth-clip fallback and has no separate chain.
            if (slot != 0 || gear.Shield != null) return 0;
            var family = gear.Weapon.Definition.Family;
            return family == WeaponFamily.Dagger || family == WeaponFamily.Axe || family == WeaponFamily.Mace ||
                family == WeaponFamily.Spear || family == WeaponFamily.Staff ? 4 : 0;
        }

        internal void Clear() { _stage = _slot = -1; _buffer = null; _acceptedIntent = default; _resting = false; }

        /// <summary>Between two strokes (no action running) the hero may turn on the spot, but walking off ends the chain.</summary>
        private bool WalkedOff(ArenaSimulation w)
        {
            if (_stage < 0 || w.ActionKind != CombatActionKind.None) { _resting = false; return false; }
            if (!_resting) { _resting = true; _restXmm = w.PlayerXmm; _restZmm = w.PlayerZmm; return false; }
            long dx = w.PlayerXmm - _restXmm, dz = w.PlayerZmm - _restZmm;
            return dx * dx + dz * dz > WalkOffMm * WalkOffMm;
        }

        internal void Observe(ArenaSimulation w, bool interrupted)
        {
            var gear = w.Progression.Equipment;
            if (_world != w || _weapon != gear.Weapon || _shield != gear.Shield || interrupted ||
                _sequence != w.ActionSequence || w.CurrentTick > _expires || w.GameOver || w.GuardHeld ||
                (_stage >= 0 && !_acceptedIntent.IsCurrent(w)) || WalkedOff(w))
                Clear();
            _world = w; _weapon = gear.Weapon; _shield = gear.Shield;
        }

        internal int Accept(ArenaSimulation w, int slot) => Accept(w, new PendingSkillIntent(slot));

        internal int Accept(ArenaSimulation w, PendingSkillIntent intent)
        {
            int slot = intent.Slot;
            int count = StrokeCount(w.Progression.Equipment, slot);
            if (!w.CombatV2 || slot > 1 || count == 0) { Clear(); return -1; }
            _stage = _slot == slot && _acceptedIntent.SameAs(intent) ? (_stage + 1) % count : 0;
            _slot = slot; _acceptedIntent = intent; _resting = false;
            _sequence = w.ActionSequence;
            _expires = w.CurrentTick + (ulong)(w.CurrentActionTiming.Total + HoldTicks);
            _buffer = null;
            return _stage;
        }

        internal bool Buffer(ArenaSimulation w, int slot) => Buffer(w, new PendingSkillIntent(slot));

        internal bool Buffer(ArenaSimulation w, PendingSkillIntent intent)
        {
            // A different target or unlock is a new intent, not permission to rewrite this buffered stroke.
            if (_stage < 0 || !_acceptedIntent.SameAs(intent) || !intent.IsCurrent(w) ||
                (w.ActionPhase != CombatPhase.Active && w.ActionPhase != CombatPhase.Recovery)) return false;
            _buffer = intent;
            return true;
        }

        internal bool TryTakeReady(ArenaSimulation w, out PendingSkillIntent intent)
        {
            intent = default;
            if (!_buffer.HasValue || w.ActionKind != CombatActionKind.None || w.Cooldowns[_buffer.Value.Slot] > 0) return false;
            intent = _buffer.Value; _buffer = null; return true;
        }

        // Compatibility for existing free-only callers/tests. Explicit input must use the typed drain.
        internal int TakeReady(ArenaSimulation w)
        {
            if (_buffer.HasValue && _buffer.Value.IsExplicit) return -1;
            return TryTakeReady(w, out var intent) ? intent.Slot : -1;
        }
    }
}
