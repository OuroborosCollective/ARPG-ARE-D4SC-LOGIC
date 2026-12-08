namespace AreArpg.Core
{
    /// <summary>One line of the memorial's inscription. Emphasis marks the two lines the owner set in italics.</summary>
    public readonly struct MemorialLine
    {
        public readonly string Text;
        public readonly bool Emphasis;
        public MemorialLine(string text, bool emphasis = false) { Text = text; Emphasis = emphasis; }
    }

    /// <summary>
    /// The memorial grave in the Totenhain of Aschenwacht (owner order 2026-12-07, #266): a broken stone whose name stayed
    /// legible, and one white flower that never wilts. It stands for itself. It is no station of Serach's lantern quest and
    /// neither the broken north grave nor the open grave; it holds no loot, opens no fight and can be neither damaged nor
    /// extinguished. Reading it and asking Serach about it write nothing: no quest, ember, ending, trust or save value
    /// changes. Name and texts are the owner's approved wording and are kept word for word.
    /// </summary>
    public static class TotenhainMemorial
    {
        public const string Contract = "AshenCrypt.Lore.Totenhain.Gedenkgrab.v1";

        /// <summary>
        /// The broken stone at the southern foot of the old ash north of the garden gate (tree footprint x -50..-46 m,
        /// z 18..22 m). That ground was never walkable, so no stored position can lie inside the stone.
        /// </summary>
        public const long StoneXmm = -48000, StoneZmm = 18400;
        /// <summary>The white flower west of the stone, between the roots, on the same never-walkable ground.</summary>
        public const long FlowerXmm = -48750, FlowerZmm = 18350;
        public const long ReachMm = 2200;

        public const string Name = "Petra Markgraf";

        public static readonly MemorialLine[] Inscription =
        {
            new MemorialLine("Petra Markgraf"),
            new MemorialLine("Ein Herz, das niemals aufhörte zu lieben", true),
            new MemorialLine("Sie gab, ohne je zu fordern."),
            new MemorialLine("Sie trug den Schmerz der Ihren, damit ihre Herzen leichter wurden."),
            new MemorialLine("In ihrer Güte lebte das Herz einer liebenden Mutter, in ihrer Nähe fand die Seele ein Zuhause."),
            new MemorialLine("Als sie von uns ging, weinte selbst die Welt."),
            new MemorialLine("Doch selbst der Tod vermochte nicht zu nehmen, was ihre Liebe hinterließ."),
            new MemorialLine("Auf ewig geliebt. Auf ewig unvergessen.", true)
        };

        public const string StoryTitle = "Ihre Geschichte – Das Herz von Immergrün";

        public static readonly string[] Story =
        {
            "Lange bevor die Asche das Land bedeckte, lebte in Immergrün eine Frau namens Petra Markgraf.",
            "Sie besaß weder eine Krone noch ein Schwert. Dennoch war ihr Herz reicher als die Schatzkammern eines jeden Königs. " +
                "Sie schenkte Trost, wo Hoffnung verloren ging, und Wärme, wo die Welt kalt geworden war. Für jene, die sie liebte, " +
                "hätte sie selbst die schwersten Bürden getragen, ohne jemals etwas dafür zu verlangen.",
            "Als ihre Lebensflamme erlosch, schien selbst der Wind für einen Augenblick zu verstummen. Die Menschen trauerten, " +
                "die Glocken klagten, und es heißt, dass selbst die Blumen Immergrüns ihre Häupter neigten.",
            "Viele Jahre später zerbrach ihr Grabstein im Totenhain. Doch ihr Name blieb lesbar. Nicht einmal die Asche " +
                "vermochte ihn auszulöschen."
        };

        /// <summary>Serach's remembrance, one paragraph each; he speaks all of it as one speech.</summary>
        public static readonly string[] SerachRemembrance =
        {
            "Petra Markgraf … Ja, ich erinnere mich.",
            "Es gibt Menschen, die hinterlassen der Welt ein Königreich. Andere hinterlassen ihr nichts als Schmerz.",
            "Doch sie hinterließ Liebe.",
            "Und glaube mir, Wanderer: Es gibt keine Flamme auf dieser Welt, die heller brennt als die Liebe einer Mutter.",
            "Bewahre ihren Namen. Manche Menschen verdienen es, die Ewigkeit zu überdauern."
        };
    }

    public sealed partial class ArenaSimulation
    {
        // Whether the name was read during this stay. It belongs to this simulation only: it is neither saved nor part of
        // the world hash, and a reload, a restart or leaving the court starts without it.
        private bool _memorialRead;

        /// <summary>Within reading reach of the memorial, in the court, alive. No quest or story state takes part.</summary>
        public bool CanReadMemorial => InCourt && !GameOver &&
            Near(TotenhainMemorial.StoneXmm, TotenhainMemorial.StoneZmm, TotenhainMemorial.ReachMm);

        /// <summary>The wanderer has read the name during this stay.</summary>
        public bool MemorialReadThisStay => _memorialRead;

        /// <summary>Reads the inscription. Changes nothing that is saved; only this stay remembers the name.</summary>
        public bool TryReadMemorial()
        {
            if (!CanReadMemorial) return false;
            _memorialRead = true;
            return true;
        }

        /// <summary>
        /// Serach speaks of her only to someone he has met who read her name during this stay. His answer leaves no memory,
        /// trust change or record.
        /// </summary>
        public bool CanAskSerachAboutMemorial => CanSpeakToSerach && Progression.SerachFirstMeeting && _memorialRead;
    }
}
