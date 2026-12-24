using System;

namespace AreArpg.Core
{
    /// <summary>The three owner-named flame decisions (#182); the concrete consequences remain the owner's.</summary>
    public enum SerachFlameChoice { None, Preserve, Extinguish, Carry }

    /// <summary>One canonical, irreversible flame decision for resident.serach.</summary>
    public readonly struct SerachFlameState : IEquatable<SerachFlameState>
    {
        public const string Section = "serach.flame";
        public const string Identity = "resident.serach";

        public SerachFlameChoice Choice { get; }

        public SerachFlameState(SerachFlameChoice choice) { Choice = choice; }

        public static SerachFlameState Default => new SerachFlameState(SerachFlameChoice.None);
        public bool IsDefault => Choice == SerachFlameChoice.None;
        public bool IsValid => Choice >= SerachFlameChoice.None && Choice <= SerachFlameChoice.Carry;

        public string Token => IsDefault ? null : IsValid ? "1," + Suffix(Choice) : null;

        private static string Suffix(SerachFlameChoice choice)
        {
            switch (choice)
            {
                case SerachFlameChoice.Preserve: return "p";
                case SerachFlameChoice.Extinguish: return "e";
                case SerachFlameChoice.Carry: return "c";
                default: return null;
            }
        }

        /// <summary>
        /// A decision may only be taken once: every concrete choice is terminal. Repeating the same state is accepted so
        /// callers can be idempotent, but no decision can replace another or be reset. The timing and consequences of the
        /// three choices belong to #182 and are deliberately not modelled here.
        /// </summary>
        public bool CanChangeTo(SerachFlameState next)
        {
            if (!IsValid || !next.IsValid) return false;
            if (this == next) return true;
            return IsDefault;
        }

        public static bool TryRead(string token, out SerachFlameState state)
        {
            switch (token)
            {
                case "1,p": state = new SerachFlameState(SerachFlameChoice.Preserve); return true;
                case "1,e": state = new SerachFlameState(SerachFlameChoice.Extinguish); return true;
                case "1,c": state = new SerachFlameState(SerachFlameChoice.Carry); return true;
                default: state = Default; return false;
            }
        }

        public bool Equals(SerachFlameState other) => Choice == other.Choice;
        public override bool Equals(object obj) => obj is SerachFlameState other && Equals(other);
        public override int GetHashCode() => (int)Choice;
        public static bool operator ==(SerachFlameState left, SerachFlameState right) => left.Equals(right);
        public static bool operator !=(SerachFlameState left, SerachFlameState right) => !left.Equals(right);
    }

    public sealed partial class CharacterProgression
    {
        public SerachFlameState SerachFlame =>
            TryGetSection(SerachFlameState.Section, out string token) && SerachFlameState.TryRead(token, out var state) ?
                state : SerachFlameState.Default;

        /// <summary>The flame section joins the world hash only when it exists, so old saves keep their hash.</summary>
        internal ulong? SerachFlameHash =>
            TryGetSection(SerachFlameState.Section, out string value) ? HashText(value) : (ulong?)null;

        internal bool RestoreSerachFlame()
        {
            // The inner Forge token loads before AC22 attaches the quest, person and court sections.
            if (Social.Forge != null && (!new SerachHistory().Replay(this, Social.Forge.Archive, true) || !RestoreRavenRefuge())) return false;
            if (!TryGetSection(SerachFlameState.Section, out string token)) return true;
            return SerachFlameState.TryRead(token, out var state) && !state.IsDefault && state.Token == token && SerachFirstMeeting;
        }

        internal bool SetSerachFlame(SerachFlameState next)
        {
            if (!next.IsValid) return false;
            var current = SerachFlame;
            if (current == next) return next.IsDefault ? !TryGetSection(SerachFlameState.Section, out _) : true;
            if (!current.CanChangeTo(next) || !SerachFirstMeeting) return false;
            SetSection(SerachFlameState.Section, next.Token);
            return true;
        }
    }
}
