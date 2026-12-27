using System;

namespace AreArpg.Core
{
    public enum PilotFjordGuestStage : byte { None, Requested, Granted, Furnished, Guarded, CrescentKnown }

    public sealed partial class CharacterProgression
    {
        private const string FjordGuestSection="transport-alchemist-guest-right.v1";
        public PilotFjordGuestStage PilotFjordGuestStage
        {
            get
            {
                if(!TryGetSection(FjordGuestSection,out var raw))return PilotFjordGuestStage.None;
                switch(raw)
                {
                    case "petition":return PilotFjordGuestStage.Requested;
                    case "grant":return PilotFjordGuestStage.Granted;
                    case "furnished":return PilotFjordGuestStage.Furnished;
                    case "guarded":return PilotFjordGuestStage.Guarded;
                    case "crescent":return PilotFjordGuestStage.CrescentKnown;
                    default:return PilotFjordGuestStage.None;
                }
            }
        }
        public bool AlchemistLodgingFurnished=>PilotFjordGuestStage>=PilotFjordGuestStage.Furnished;
        public bool AlchemistFluchtProtectionFulfilled=>PilotFjordGuestStage>=PilotFjordGuestStage.Guarded;
        public bool KnowsAlchemistCrescentMark=>PilotFjordGuestStage==PilotFjordGuestStage.CrescentKnown;
        internal bool AdvancePilotFjordGuestStage(PilotFjordGuestStage next)
        {
            if(!AcceptedAlchemistEscape||!EnteredAlchemistFjordFissure||
                next!=(PilotFjordGuestStage)((int)PilotFjordGuestStage+1))return false;
            string token;
            switch(next)
            {
                case PilotFjordGuestStage.Requested:token="petition";break;
                case PilotFjordGuestStage.Granted:token="grant";break;
                case PilotFjordGuestStage.Furnished:token="furnished";break;
                case PilotFjordGuestStage.Guarded:token="guarded";break;
                case PilotFjordGuestStage.CrescentKnown:token="crescent";break;
                default:return false;
            }
            SetSection(FjordGuestSection,token);return true;
        }
        private bool RestorePilotFjordGuestRight()
        {
            if(!RestoreSlateTrail())return false;
            if(TryGetSection(FjordGuestSection,out var raw)&&
                (!AcceptedAlchemistEscape||!EnteredAlchemistFjordFissure||PilotFjordGuestStage==PilotFjordGuestStage.None))return false;
            if(AdmittedAlchemistFjordFissure&&PilotHiddenFjordVisit.HasValue)
            {
                var v=PilotHiddenFjordVisit.Value;
                if(v.WorldXmm<=OpenWorldPilotHiddenFjordLayout.EntryX&&
                    !OpenWorldPilotFjordGuestLayout.CanStand(v.WorldXmm,v.WorldZmm,AlchemistLodgingFurnished))return false;
            }
            return true;
        }
    }

    public sealed partial class ArenaSimulation
    {
        private bool AtPilotFjordGuestSite(long x,long z)
        {
            var p=Progression;var v=p.PilotHiddenFjordVisit;
            if(!p.AcceptedAlchemistEscape||!p.EnteredAlchemistFjordFissure||!v.HasValue||!HiddenFjordAnchor(v.Value))return false;
            long dx=v.Value.WorldXmm-x,dz=v.Value.WorldZmm-z;
            return Math.Abs(dx)<=1450&&Math.Abs(dz)<=1450&&dx*dx+dz*dz<=1450L*1450;
        }
        public bool AtPilotFjordMeeting=>AtPilotFjordGuestSite(OpenWorldPilotFjordGuestLayout.MeetingX,OpenWorldPilotFjordGuestLayout.MeetingZ);
        public bool AtPilotFjordLodging=>AtPilotFjordGuestSite(OpenWorldPilotFjordGuestLayout.LodgingX,OpenWorldPilotFjordGuestLayout.LodgingZ);
        public bool AtPilotFjordGuard=>AtPilotFjordGuestSite(OpenWorldPilotFjordGuestLayout.GuardX,OpenWorldPilotFjordGuestLayout.GuardZ);
        public SocialResult TryRequestAlchemistRefuge()
        {
            if(!AtPilotFjordMeeting||!Progression.AdvancePilotFjordGuestStage(PilotFjordGuestStage.Requested))return new SocialResult{Text="Begleite den Meisteralchemisten zum Versammlungsplatz."};
            return new SocialResult{Accepted=true,Text="Meisteralchemist: Ich suche keinen neuen Herrn. Nur einen Ort, an dem ich wieder Nein sagen darf."};
        }
        public SocialResult TryGrantAlchemistRefuge()
        {
            if(!AtPilotFjordMeeting||!Progression.AdvancePilotFjordGuestStage(PilotFjordGuestStage.Granted))return new SocialResult{Text="Zuerst muss der Meisteralchemist selbst um Zuflucht bitten."};
            // Invitation is not clan friendship. The inherited office is separate from known clan trust.
            return new SocialResult{Accepted=true,Text=Progression.HoldsWickwardenOffice
                ?"Dorfsprecher: Unser Zugang muss verborgen bleiben. Der Meisteralchemist erhält Schutz, du erhältst begrenztes Geleit. Die Forderung nach Wiedergutmachung bleibt."
                :"Dorfsprecher: Unser Zugang muss verborgen bleiben. Der Meisteralchemist erhält Schutz."};
        }
        public SocialResult TryFurnishAlchemistLodging()
        {
            var v=Progression.PilotHiddenFjordVisit;
            if(!AtPilotFjordLodging||!v.HasValue||!OpenWorldPilotFjordGuestLayout.CanStand(v.Value.WorldXmm,v.Value.WorldZmm,true)||
                !Progression.AdvancePilotFjordGuestStage(PilotFjordGuestStage.Furnished))return new SocialResult{Text="Richte die gewährte Unterkunft ein."};
            return new SocialResult{Accepted=true,Text="Die Unterkunft ist eingerichtet. Eine Wache fehlt noch."};
        }
        public SocialResult TryPostAlchemistGuard()
        {
            if(!AtPilotFjordGuard||!Progression.AdvancePilotFjordGuestStage(PilotFjordGuestStage.Guarded))return new SocialResult{Text="Richte zuerst die Unterkunft ein und gehe zum Wachposten."};
            return new SocialResult{Accepted=true,Text="Die Unterkunft ist eingerichtet und bewacht. Der Fluchtschutz ist erfüllt."};
        }
        public SocialResult TryHearAlchemistTransportClue()
        {
            if(!AtPilotFjordLodging||!Progression.AdvancePilotFjordGuestStage(PilotFjordGuestStage.CrescentKnown))return new SocialResult{Text="Sprich erst nach erreichtem Schutz mit dem Meisteralchemisten."};
            return new SocialResult{Accepted=true,Text="Meisteralchemist: Am Boden meiner Liefergefäße war ein kleiner Halbmond eingeritzt. Suche an der nächsten Transportstelle nach dieser Kennzeichnung."};
        }
    }
}
