using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Kiva.Core;
using Kiva.Player;

namespace Kiva.Tests
{
    // Each test sends one whole-device state per frame. Several queued Press calls on one device
    // would each copy the old state and undo one another.
    public sealed class WorkshopInputTests : InputTestFixture
    {
        Keyboard keyboard;
        Gamepad gamepad;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            gamepad = InputSystem.AddDevice<Gamepad>();
            GameInput.Reset();
            GameInput.SetGameplayEnabled(true);
        }

        public override void TearDown()
        {
            GameInput.Reset();
            base.TearDown();
        }

        void Frame(params Key[] held)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            InputSystem.Update();
        }

        [Test]
        public void EveryActionTheReaderUsesExists()
        {
            Assert.That(GameInput.Asset, Is.Not.Null, "Addressables " + GameInput.AssetPath);
            foreach (var name in new[] { "Move", "Walk", "Look", "LookStick", "Jump", "Jetpack", "Boost", "Attack", "Primary", "Secondary",
                         "Tool1", "Tool2", "Tool3", "CycleScroll", "CyclePrevious", "CycleNext", "Retry", "Restart" })
                Assert.That(GameInput.Action(name), Is.Not.Null, name);
        }

        [Test]
        public void AttackAndToolButtonsAreIndependentOfTheNumberKeys()
        {
            Frame(Key.Digit4);
            WorkshopInput.Read(out var unused);
            Assert.That(unused.selectMask, Is.Zero);
            Assert.That(unused.attack, Is.False);

            var mouse = Mouse.current;
            Press(mouse.leftButton);
            WorkshopInput.Read(out var strike);
            Assert.That(strike.attack);
            Assert.That(strike.primary || strike.secondary, Is.False);
            Release(mouse.leftButton);
            Press(mouse.rightButton);
            WorkshopInput.Read(out var tool);
            Assert.That(tool.primary);
            Assert.That(tool.attack || tool.secondary, Is.False);
            Release(mouse.rightButton);
            Frame(Key.F);
            WorkshopInput.Read(out var exitPortal);
            Assert.That(exitPortal.secondary);
            Assert.That(exitPortal.attack || exitPortal.primary, Is.False);
        }

        [Test]
        public void KeyboardMovesJumpsAndSelects()
        {
            Frame(Key.W, Key.Space, Key.Digit2);

            Assert.That(WorkshopInput.Read(out var input), Is.True);
            Assert.That(input.movement.y, Is.EqualTo(1).Within(1e-4f));
            Assert.That(input.spacePressed, Is.True);
            Assert.That(input.ascendHeld, Is.True);
            Assert.That(input.selectMask, Is.EqualTo(1 << 1));
        }

        [Test]
        public void HeldKeysAreNotPressedAgainNextFrame()
        {
            Frame(Key.Space);
            InputSystem.Update();

            WorkshopInput.Read(out var input);
            Assert.That(input.spacePressed, Is.False);
            Assert.That(input.ascendHeld, Is.True);
        }

        [Test]
        public void DiagonalKeysDoNotMoveFaster()
        {
            Frame(Key.W, Key.D, Key.UpArrow);

            WorkshopInput.Read(out var input);
            Assert.That(input.movement.magnitude, Is.EqualTo(1).Within(1e-4f));
        }

        [Test]
        public void HeldWalkSlowsGroundMovementOnly()
        {
            Frame(Key.W, Key.LeftCtrl);
            WorkshopInput.Read(out var walking);
            WorkshopInput.Read(out var flying, flying: true);
            Assert.That(walking.movement.y, Is.EqualTo(WorkshopMotor.WalkSpeed / WorkshopMotor.GroundSpeed).Within(1e-4f));
            Assert.That(flying.movement.y, Is.EqualTo(1).Within(1e-4f));
            Frame(Key.W);
            WorkshopInput.Read(out var running);
            Assert.That(running.movement.y, Is.EqualTo(1).Within(1e-4f));
        }

        [Test]
        public void GamepadDrivesTheSameCommands()
        {
            var state = new GamepadState { leftStick = new Vector2(0, -1) }
                .WithButton(GamepadButton.North)
                .WithButton(GamepadButton.RightShoulder);
            InputSystem.QueueStateEvent(gamepad, state);
            InputSystem.Update();

            WorkshopInput.Read(out var input);
            Assert.That(input.movement.y, Is.LessThan(-.9f));
            Assert.That(input.jetpackPressed, Is.True);
            Assert.That(input.cycle, Is.EqualTo(1));
        }

        [Test]
        public void NothingIsReadWhileGameplayInputIsOff()
        {
            GameInput.SetGameplayEnabled(false);
            Frame(Key.Space);
            Assert.That(WorkshopInput.Read(out _), Is.False);
        }
    }
}
