using System;

namespace RealityStrike.Domain
{
    public sealed class TrainingRound
    {
        readonly TrainingRules rules;
        double elapsed;
        double nextShotAt;
        double? reloadAt;
        bool pendingShot;

        public int Health { get; private set; }
        public int Ammo { get; private set; }
        public int Reserve { get; private set; }
        public int Score { get; private set; }
        public float SecondsLeft => (float)(rules.RoundSeconds - elapsed);
        public float ReloadRemaining => (float)((reloadAt ?? elapsed) - elapsed);
        public bool Reloading => reloadAt.HasValue;
        public bool Finished => Health == 0 || SecondsLeft <= 0 || (Ammo == 0 && Reserve == 0 && !pendingShot);

        public TrainingRound(TrainingRules rules)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            this.rules = rules.Snapshot();
            Health = rules.MaxHealth;
            Ammo = rules.MagazineSize;
            Reserve = rules.StartingReserve;
        }

        // Only the active game loop advances time. Never finish a reload from an animation callback.
        public void Tick(float delta)
        {
            if (!(delta > 0) || float.IsInfinity(delta)) return;
            pendingShot = false;
            if (Finished) return;

            elapsed = Math.Min(rules.RoundSeconds, elapsed + delta);
            if (reloadAt.HasValue && elapsed >= reloadAt.Value)
            {
                int transfer = Math.Min(rules.MagazineSize - Ammo, Reserve);
                Ammo += transfer;
                Reserve -= transfer;
                reloadAt = null;
            }
            if (Finished) reloadAt = null;
        }

        public bool TryFire()
        {
            if (Finished || Reloading || Ammo == 0 || elapsed < nextShotAt) return false;
            Ammo--;
            nextShotAt = elapsed + rules.ShotInterval;
            pendingShot = true;
            return true;
        }

        // A swap changes future intervals without cancelling the current cooldown or reload.
        public void SetShotInterval(float seconds)
        {
            if (!(seconds > 0) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            rules.ShotInterval = seconds;
        }

        public bool TryReload()
        {
            if (Finished || Reloading || Ammo == rules.MagazineSize || Reserve == 0) return false;
            pendingShot = false;
            reloadAt = elapsed + rules.ReloadSeconds;
            return true;
        }

        // Resolve a hit in the firing frame. Each accepted shot can score at most once.
        public bool HitTarget()
        {
            if (!pendingShot || Finished) return false;
            pendingShot = false;
            Score = (int)Math.Min(int.MaxValue, (long)Score + rules.PointsPerHit);
            return true;
        }

        // An expired target costs health. A shot that misses only consumes energy.
        public void MissTarget()
        {
            if (Finished) return;
            pendingShot = false;
            Health = Math.Max(0, Health - rules.MissPenalty);
            if (Finished) reloadAt = null;
        }
    }
}
