namespace AreArpg.Core
{
    // A pilot-only compatibility section for an actually completed/inactive original
    // Journey. The whole original city record remains owned by Journey, never by the hub.
    public sealed partial class CharacterProgression
    {
        private const string PilotParkedJourneyId="openworld-parked-journey.v1";
        internal bool AllowsPilotParkedJourney => CanParkPilotJourney &&
            _sections.TryGetValue(PilotParkedJourneyId, out var value) && value == "parked";
        internal bool CanParkPilotJourney =>
            EntryAct==2&&Journey.Active&&Journey.Location==0&&Freight.Reported&&Woodland.ReachedAschenzoll;
        internal void SetPilotParkedJourney(bool value)
        {
            if(value)SetSection(PilotParkedJourneyId,"parked");else _sections.Remove(PilotParkedJourneyId);
        }
        private bool RestorePilotParkedJourney()=>!_sections.ContainsKey(PilotParkedJourneyId)||AllowsPilotParkedJourney;
    }
}
