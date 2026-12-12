using AreArpg.Core;

namespace AreArpg.UnityClient
{
    internal enum MeleeForm { None, Sword, SwordShield, GreatAxe, Greatsword }

    // Transient player input, like the touch queue. Only ActivateSkill can spend resources or start a strike.
    internal sealed class StandingMeleeChain
    {
        // Five 100-ms ticks keep a deliberate follow-up connected after the strike ends.
        internal const int HoldTicks = 5;
        private ArenaSimulation _world;
        private WeaponItem _weapon, _shield;
        private ulong _sequence, _expires;
        private int _slot = -1, _stage = -1, _buffer = -1;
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

        internal void Clear() { _stage = _slot = _buffer = -1; _resting = false; }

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
                _sequence != w.ActionSequence || w.CurrentTick > _expires || w.GameOver || w.GuardHeld || WalkedOff(w))
                Clear();
            _world = w; _weapon = gear.Weapon; _shield = gear.Shield;
        }

        internal int Accept(ArenaSimulation w, int slot)
        {
            int count = StrokeCount(w.Progression.Equipment, slot);
            if (!w.CombatV2 || slot > 1 || count == 0) { Clear(); return -1; }
            _stage = _slot == slot ? (_stage + 1) % count : 0;
            _slot = slot; _resting = false;
            _sequence = w.ActionSequence;
            _expires = w.CurrentTick + (ulong)(w.CurrentActionTiming.Total + HoldTicks);
            _buffer = -1;
            return _stage;
        }

        internal bool Buffer(ArenaSimulation w, int slot)
        {
            // Coalesce taps throughout impact and recovery; Core still admits the next strike.
            if (slot != _slot || _stage < 0 ||
                (w.ActionPhase != CombatPhase.Active && w.ActionPhase != CombatPhase.Recovery)) return false;
            _buffer = slot;
            return true;
        }

        internal int TakeReady(ArenaSimulation w)
        {
            if (_buffer < 0 || w.ActionKind != CombatActionKind.None || w.Cooldowns[_buffer] > 0) return -1;
            int slot = _buffer; _buffer = -1; return slot;
        }
    }
}
