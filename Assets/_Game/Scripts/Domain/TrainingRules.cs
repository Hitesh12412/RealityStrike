using System;

namespace RealityStrike.Domain
{
    [Serializable]
    public sealed class TrainingRules
    {
        public int MaxHealth = 100;
        public int MagazineSize = 30;
        public int StartingReserve = 90;
        public int ReserveCap = 180;
        public float RoundSeconds = 180f;
        public float ReloadSeconds = 1.5f;
        public float ShotInterval = 0.2f;
        public int PointsPerHit = 10;
        public int MissPenalty = 10;

        // Inspector edits to a shared asset must not change a round already in play.
        internal TrainingRules Snapshot()
        {
            if (MaxHealth < 1 || MagazineSize < 1 || StartingReserve < 0 || StartingReserve > ReserveCap
                || PointsPerHit < 1 || MissPenalty < 1 || !ValidDuration(RoundSeconds)
                || !ValidDuration(ReloadSeconds) || !ValidDuration(ShotInterval))
                throw new ArgumentException("Invalid training rules. Check the training configuration.");

            return (TrainingRules)MemberwiseClone();
        }

        static bool ValidDuration(float seconds) => seconds > 0 && !float.IsInfinity(seconds);
    }
}
