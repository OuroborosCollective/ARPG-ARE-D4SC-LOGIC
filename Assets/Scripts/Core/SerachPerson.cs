using System;

namespace AreArpg.Core
{
    /// <summary>Serach's form: the wickwarden of the bell court or a human who can die (#182).</summary>
    public enum SerachRole { Wickwarden, Human }

    /// <summary>Whether Serach is alive; the dead figure keeps its archive but no longer speaks.</summary>
    public enum SerachLife { Alive, Dead }

    /// <summary>
    /// One canonical person state for resident.serach. The default (wickwarden, alive) is the absence of the save section,
    /// so every old save stays byte-identical. Only the wickwarden alive, human alive and human dead states exist; the
    /// transitions are monotone and never invent the conditions #182 still owns.
    /// </summary>
    public readonly struct SerachPersonState : IEquatable<SerachPersonState>
    {
        public const string Section = "serach.person";
        public const string Identity = "resident.serach";

        public SerachRole Role { get; }
        public SerachLife Life { get; }

        public SerachPersonState(SerachRole role, SerachLife life)
        {
            Role = role;
            Life = life;
        }

        public static SerachPersonState Default => new SerachPersonState(SerachRole.Wickwarden, SerachLife.Alive);

        public bool IsDefault => Role == SerachRole.Wickwarden && Life == SerachLife.Alive;

        public bool IsValid =>
            Role == SerachRole.Human && (Life == SerachLife.Alive || Life == SerachLife.Dead) ||
            Role == SerachRole.Wickwarden && Life == SerachLife.Alive;

        public bool CanSpeak => Life == SerachLife.Alive;

        /// <summary>The canonical section token; null for the default, which has no section at all.</summary>
        public string Token => IsDefault ? null : IsValid ? (Role == SerachRole.Human ? "1,h" : "1,d") + (Life == SerachLife.Alive ? "a" : "x") : null;

        /// <summary>Only the wickwarden may become human, and only a living human may die; nothing returns.</summary>
        public bool CanChangeTo(SerachPersonState next)
        {
            if (!IsValid || !next.IsValid) return false;
            if (this == next) return true;
            return Role == SerachRole.Wickwarden && Life == SerachLife.Alive && next.Role == SerachRole.Human && next.Life == SerachLife.Alive ||
                Role == SerachRole.Human && Life == SerachLife.Alive && next.Role == SerachRole.Human && next.Life == SerachLife.Dead;
        }

        /// <summary>The default is the absence of a section, not a token; every other state has exactly one spelling.</summary>
        public static bool TryRead(string token, out SerachPersonState state)
        {
            switch (token)
            {
                case "1,ha": state = new SerachPersonState(SerachRole.Human, SerachLife.Alive); return true;
                case "1,hx": state = new SerachPersonState(SerachRole.Human, SerachLife.Dead); return true;
                default: state = Default; return false;
            }
        }

        public bool Equals(SerachPersonState other) => Role == other.Role && Life == other.Life;

        public override bool Equals(object obj) => obj is SerachPersonState other && Equals(other);

        public override int GetHashCode() => ((int)Role << 1) ^ (int)Life;

        public static bool operator ==(SerachPersonState left, SerachPersonState right) => left.Equals(right);

        public static bool operator !=(SerachPersonState left, SerachPersonState right) => !left.Equals(right);
    }

    public sealed partial class CharacterProgression
    {
        /// <summary>Serach's current person state; the default when the save has no section.</summary>
        public SerachPersonState SerachPerson =>
            TryGetSection(SerachPersonState.Section, out string token) && SerachPersonState.TryRead(token, out var state) ?
                state : SerachPersonState.Default;

        /// <summary>The person section joins the world hash only when it exists, so old saves keep their hash.</summary>
        internal ulong? SerachPersonHash =>
            TryGetSection(SerachPersonState.Section, out string value) ? HashText(value) : (ulong?)null;

        /// <summary>Rejects a forged or impossible section; absence is the wickwarden alive and stays byte-identical.</summary>
        internal bool RestoreSerachPerson()
        {
            if (!TryGetSection(SerachPersonState.Section, out string token)) return true;
            return SerachPersonState.TryRead(token, out var state) && !state.IsDefault && state.Token == token && SerachFirstMeeting;
        }

        /// <summary>
        /// The only writer of the person state. The conditions for becoming human or dying belong to #182; this refuses a
        /// direct death, a resurrection and a return to the wickwarden, and is idempotent for a repeated state.
        /// </summary>
        internal bool SetSerachPerson(SerachPersonState next)
        {
            if (!next.IsValid) return false;
            var current = SerachPerson;
            if (current == next) return next.IsDefault ? !TryGetSection(SerachPersonState.Section, out _) : true;
            if (!current.CanChangeTo(next) || !SerachFirstMeeting) return false;
            SetSection(SerachPersonState.Section, next.Token);
            return true;
        }
    }
}
