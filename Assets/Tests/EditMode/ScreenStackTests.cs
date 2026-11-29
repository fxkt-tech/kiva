using NUnit.Framework;
using Kiva.Core;

namespace Kiva.Tests
{
    public sealed class ScreenStackTests
    {
        sealed class FakeScreen : IScreen
        {
            public bool IsOpen { get; set; } = true;
            public int Backs { get; private set; }
            public void Back() => Backs++;
        }

        [Test]
        public void BackGoesToTheTopmostOpenScreen()
        {
            var stack = new ScreenStack();
            var root = new FakeScreen();
            var sheet = new FakeScreen();
            stack.Push(root);
            stack.Push(sheet);

            Assert.That(stack.Back(), Is.True);
            Assert.That(sheet.Backs, Is.EqualTo(1));
            Assert.That(root.Backs, Is.Zero);
        }

        [Test]
        public void ClosedScreensAreSkipped()
        {
            var stack = new ScreenStack();
            var root = new FakeScreen();
            var sheet = new FakeScreen { IsOpen = false };
            stack.Push(root);
            stack.Push(sheet);

            stack.Back();
            Assert.That(root.Backs, Is.EqualTo(1));
            Assert.That(sheet.Backs, Is.Zero);
        }

        [Test]
        public void PushingAgainMovesAScreenToTheTop()
        {
            var stack = new ScreenStack();
            var first = new FakeScreen();
            var second = new FakeScreen();
            stack.Push(first);
            stack.Push(second);
            stack.Push(first);

            Assert.That(stack.Count, Is.EqualTo(2));
            Assert.That(stack.Top, Is.SameAs(first));
        }

        [Test]
        public void RemovedAndClearedScreensReceiveNothing()
        {
            var stack = new ScreenStack();
            var root = new FakeScreen();
            var sheet = new FakeScreen();
            stack.Push(root);
            stack.Push(sheet);
            stack.Remove(sheet);
            stack.Back();
            Assert.That(sheet.Backs, Is.Zero);
            Assert.That(root.Backs, Is.EqualTo(1));

            stack.Clear();
            Assert.That(stack.Back(), Is.False);
            Assert.That(stack.Top, Is.Null);
        }
    }
}
