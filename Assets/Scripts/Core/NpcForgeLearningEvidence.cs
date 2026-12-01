using System;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        private LearningEvidenceRecorder learningEvidence;
        /// <summary>External transient replay observer. Absent by default and deliberately excluded from saves/world hashes.</summary>
        public LearningEvidenceRecorder LearningEvidence
        {
            get => learningEvidence;
            set
            {
                if (value != null && value.Seed != _runSeed) throw new ArgumentException("Learning evidence belongs to another world seed");
                learningEvidence = value;
            }
        }
    }
}
