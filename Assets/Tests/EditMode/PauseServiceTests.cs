using NUnit.Framework;
using UnityEngine;
using Kiva.Core;

namespace Kiva.Tests
{
    public sealed class PauseServiceTests
    {
        float savedScale;

        [SetUp]
        public void SetUp()
        {
            savedScale = Time.timeScale;
            PauseService.EndSession();
        }

        [TearDown]
        public void TearDown()
        {
            PauseService.EndSession();
            GameInput.Reset();
            Time.timeScale = savedScale;
            AudioListener.pause = false;
        }

        [Test]
        public void PauseStopsTimeAndResumeRestoresTheEarlierSpeed()
        {
            Time.timeScale = 8; // The replay bench runs levels fast.
            PauseService.BeginSession();

            Assert.That(PauseService.SetPaused(true), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(AudioListener.pause, Is.True);
            Assert.That(GameInput.GameplayEnabled, Is.False);

            Assert.That(PauseService.SetPaused(false), Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(8));
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(GameInput.GameplayEnabled, Is.True);
        }

        [Test]
        public void RepeatingTheSameStateReportsNoChange()
        {
            PauseService.BeginSession();
            int changes = 0;
            void Count(bool _) => changes++;
            PauseService.Changed += Count;
            try
            {
                PauseService.SetPaused(true);
                PauseService.SetPaused(true);
                Assert.That(changes, Is.EqualTo(1));
            }
            finally { PauseService.Changed -= Count; }
        }

        [Test]
        public void EndingASessionWhilePausedRestoresTime()
        {
            Time.timeScale = 1;
            PauseService.BeginSession();
            PauseService.SetPaused(true);

            PauseService.EndSession();
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Assert.That(PauseService.Paused, Is.False);
            Assert.That(PauseService.InSession, Is.False);
            Assert.That(AudioListener.pause, Is.False);
            Assert.That(GameInput.GameplayEnabled, Is.False);
        }
    }
}
