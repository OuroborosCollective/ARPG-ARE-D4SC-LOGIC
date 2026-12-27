namespace AreArpg.Core
{
    // One canonical hearing receipt in the existing player save owner. Not a second quest authority.
    // In particular, do not enable Forge merely to store a clue on a legacy character: that would change
    // WorldSkyClock from CurrentTick to a new archive clock during the original curfew.
    public sealed partial class CharacterProgression
    {
        internal const string AlchemistCurfewContext="transport-alchemist-lead.v1";
        private const string AlchemistCurfewToken="heard-at-curfew";

        public bool HeardAlchemistCurfewHint =>
            TryGetSection(AlchemistCurfewContext,out var value)&&value==AlchemistCurfewToken;

        // Only the accepted historic dialogue, or a real curfew exit on its prospective copied world.
        // This is knowledge of the rumor, NOT proof of a witness, delivery, or admission.
        internal void RememberAlchemistCurfewHint()
        {
            if(!HeardAlchemistCurfewHint)SetSection(AlchemistCurfewContext,AlchemistCurfewToken);
        }

        private bool RestorePilotTransportLead() =>
            !TryGetSection(AlchemistCurfewContext,out var value)||(value==AlchemistCurfewToken&&Freight.Reported);
    }
}
