using System;
using AshenCrypt.MemoryForge;

namespace AreArpg.Core
{
    public sealed partial class ArenaSimulation
    {
        private LearningEvidenceRecorder learningEvidence;
        private ShadowEvaluationRecorder shadowEvaluation;
        private ShadowEvaluationRotation shadowRotation = ShadowEvaluationRotation.ThreeOfHundred;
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
        /// <summary>External transient shadow observer. Absent by default and deliberately excluded from saves/world hashes.</summary>
        public ShadowEvaluationRecorder ShadowEvaluation
        {
            get => shadowEvaluation;
            set
            {
                if (value != null && value.Seed != _runSeed) throw new ArgumentException("Shadow evaluation belongs to another world seed");
                shadowEvaluation = value;
            }
        }
        /// <summary>Deterministic 3-of-100 sampling policy for the opt-in shadow observer. EveryTick is an explicit
        /// full-capture fixture mode; the default never changes authoritative simulation state.</summary>
        public ShadowEvaluationRotation ShadowRotation
        {
            get => shadowRotation;
            set => shadowRotation = value ?? throw new ArgumentNullException(nameof(value));
        }
    }
}
