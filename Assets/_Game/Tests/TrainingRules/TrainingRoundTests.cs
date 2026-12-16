using System;
using NUnit.Framework;
using RealityStrike.Domain;

namespace RealityStrike.Tests
{
    public sealed class TrainingRoundTests
    {
        [Test]
        public void ChangingStyleCannotSkipCooldownOrGrantEnergy()
        {
            var round = new TrainingRound(new TrainingRules());
            round.SetShotInterval(.26f);
            Assert.True(round.TryFire());
            round.SetShotInterval(.14f);
            round.Tick(.16f);
            Assert.False(round.TryFire());
            round.Tick(.12f);
            Assert.True(round.TryFire());
            round.Tick(.15f);
            Assert.True(round.TryFire());
            Assert.AreEqual(27,round.Ammo);
            Assert.Throws<ArgumentOutOfRangeException>(() => round.SetShotInterval(0));
        }

        [Test]
        public void OnlyOneImmediateHitPerAcceptedShot()
        {
            var game = new TrainingRound(new TrainingRules());
            Assert.IsFalse(game.HitTarget());
            Assert.IsTrue(game.TryFire());
            Assert.IsTrue(game.HitTarget());
            Assert.IsFalse(game.HitTarget());
            Assert.AreEqual(10, game.Score);
            Assert.IsFalse(game.TryFire());
            game.Tick(0.125f);
            Assert.IsFalse(game.TryFire());
            Assert.AreEqual(29, game.Ammo);
            game.Tick(0.125f);
            Assert.IsTrue(game.TryFire());
            game.Tick(0.1f);
            Assert.IsFalse(game.HitTarget());
            Assert.AreEqual(10, game.Score);
            Assert.AreEqual(100, game.Health);
        }

        [Test]
        public void ReloadRejectsSpamAndTransfersExactlyOnce()
        {
            var game = new TrainingRound(new TrainingRules());
            Assert.IsFalse(game.TryReload());
            Assert.IsTrue(game.TryFire());
            Assert.IsTrue(game.TryReload());
            game.Tick(1f);
            Assert.IsFalse(game.TryReload());
            Assert.IsFalse(game.TryFire());
            Assert.IsFalse(game.HitTarget());
            Assert.AreEqual(0.5f, game.ReloadRemaining);
            Assert.AreEqual(29, game.Ammo);
            Assert.AreEqual(90, game.Reserve);
            game.Tick(0.5f);
            Assert.IsFalse(game.Reloading);
            Assert.AreEqual(0f, game.ReloadRemaining);
            Assert.AreEqual(30, game.Ammo);
            Assert.AreEqual(89, game.Reserve);
            Assert.IsTrue(game.TryFire());
            game.Tick(2f);
            Assert.AreEqual(29, game.Ammo);
            Assert.AreEqual(89, game.Reserve);
        }

        [Test]
        public void EmptyMagazineCanReloadFromPartialReserveAndScoreFinalCell()
        {
            var rules = new TrainingRules { MagazineSize = 2, StartingReserve = 1 };
            var game = new TrainingRound(rules);
            Assert.IsTrue(game.TryFire());
            game.Tick(rules.ShotInterval);
            Assert.IsTrue(game.TryFire());
            game.Tick(rules.ShotInterval);
            Assert.AreEqual(0, game.Ammo);
            Assert.IsFalse(game.TryFire());
            Assert.IsFalse(game.Finished);
            Assert.IsTrue(game.TryReload());
            game.Tick(3f);
            Assert.AreEqual(1, game.Ammo);
            Assert.AreEqual(0, game.Reserve);
            Assert.IsFalse(game.TryReload());
            Assert.IsTrue(game.TryFire());
            Assert.IsTrue(game.HitTarget());
            Assert.AreEqual(10, game.Score);
            Assert.IsTrue(game.Finished);
            Assert.IsFalse(game.TryReload());
            Assert.IsFalse(game.TryFire());
        }

        [Test]
        public void FinalMissEndsOnNextTick()
        {
            var game = new TrainingRound(new TrainingRules { MagazineSize = 1, StartingReserve = 0 });
            Assert.IsTrue(game.TryFire());
            game.Tick(0.1f);
            Assert.IsTrue(game.Finished);
            Assert.IsFalse(game.HitTarget());
            Assert.AreEqual(0, game.Score);
        }

        [Test]
        public void TargetExpiryClampsAtZeroAndCancelsPendingReload()
        {
            var game = new TrainingRound(new TrainingRules { MaxHealth = 15 });
            game.MissTarget();
            Assert.AreEqual(5, game.Health);
            Assert.IsTrue(game.TryFire());
            Assert.IsTrue(game.TryReload());
            game.MissTarget();
            Assert.AreEqual(0, game.Health);
            Assert.IsTrue(game.Finished);
            Assert.IsFalse(game.Reloading);
            game.Tick(2f);
            game.MissTarget();
            Assert.IsFalse(game.TryFire());
            Assert.IsFalse(game.TryReload());
            Assert.IsFalse(game.HitTarget());
            Assert.AreEqual(0, game.Health);
            Assert.AreEqual(29, game.Ammo);
            Assert.AreEqual(90, game.Reserve);
            Assert.AreEqual(180f, game.SecondsLeft);
        }

        [Test]
        public void TimerEndsRoundWithoutFinishingLateReloadAndReplayResets()
        {
            var rules = new TrainingRules();
            var game = new TrainingRound(rules);
            game.Tick(179f);
            game.MissTarget();
            game.TryFire();
            game.HitTarget();
            game.TryReload();
            game.Tick(4f);
            Assert.AreEqual(0f, game.SecondsLeft);
            Assert.IsTrue(game.Finished);
            Assert.IsFalse(game.Reloading);
            Assert.IsFalse(game.TryFire());
            Assert.IsFalse(game.TryReload());
            Assert.AreEqual(29, game.Ammo);
            Assert.AreEqual(10, game.Score);
            var replay = new TrainingRound(rules);
            Assert.AreEqual(180f, replay.SecondsLeft);
            Assert.AreEqual(100, replay.Health);
            Assert.AreEqual(30, replay.Ammo);
            Assert.AreEqual(90, replay.Reserve);
            Assert.AreEqual(0, replay.Score);
            Assert.IsFalse(replay.Finished);
            Assert.IsTrue(replay.TryFire());
        }

        [Test]
        public void BadTimeSamplesCannotAdvanceOrCorruptTheClock()
        {
            var game = new TrainingRound(new TrainingRules());
            game.TryFire();
            game.TryReload();
            game.Tick(0f);
            game.Tick(-5f);
            game.Tick(float.NaN);
            game.Tick(float.PositiveInfinity);
            Assert.AreEqual(180f, game.SecondsLeft);
            Assert.AreEqual(1.5f, game.ReloadRemaining);
        }

        [Test]
        public void RoundValidatesAndSnapshotsTuning()
        {
            Assert.Throws<ArgumentNullException>(() => new TrainingRound(null));
            Assert.Throws<ArgumentException>(() => new TrainingRound(new TrainingRules { StartingReserve = 181 }));
            Assert.Throws<ArgumentException>(() => new TrainingRound(new TrainingRules { ReloadSeconds = float.NaN }));
            var rules = new TrainingRules { PointsPerHit = 25 };
            var game = new TrainingRound(rules);
            rules.PointsPerHit = 0;
            rules.RoundSeconds = 1f;
            game.TryFire();
            game.HitTarget();
            Assert.AreEqual(25, game.Score);
            Assert.AreEqual(180f, game.SecondsLeft);
        }
    }
}
