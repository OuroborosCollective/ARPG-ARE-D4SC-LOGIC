namespace AreArpg.UnityClient
{
    /// <summary>
    /// Serach speaks his open page with the recorded sentences of <see cref="SerachVoice"/>: a conversation page (also the
    /// Totenhain memorial he speaks), otherwise his bark in the forecourt. A new page replaces the old voice; closing the
    /// conversation, his bark ending or his death silences him. Pages without a full recording stay silent.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private string _voicedSerachPage;

        private void UpdateSerachVoice()
        {
            string page = null;
            if (_worldConversation != null)
            {
                if (_worldConversation.Kind == WorldTargetKind.Serach || _worldConversation.Kind == WorldTargetKind.Memorial)
                    page = WorldDialogueLine(_worldConversation);
            }
            else if (_serachBark != null) page = _serachBark;
            if (page == _voicedSerachPage) return;
            _voicedSerachPage = page;
            if (_atmosphere == null) return;
            if (page == null) _atmosphere.StopCharacter();
            else _atmosphere.SpeakCharacter(SerachVoice.Clips(page));
        }
    }
}
