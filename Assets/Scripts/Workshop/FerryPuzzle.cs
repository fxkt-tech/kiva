using System;
using UnityEngine;
using Kiva.Core;
using Kiva.Lobby;
using Kiva.Player;
using Kiva.Portals;
using Kiva.UI;

namespace Kiva.Workshop
{
    public sealed class FerryPuzzle : MonoBehaviour
    {
        [Tooltip("角色的移动、相机和输入。")]
        [SerializeField] WorkshopMotor motor;
        [Tooltip("时空枪放出的一对门。")]
        [SerializeField] PortalWindow[] windows;
        [Tooltip("可安装的装置：弹弹菇和风扇。")]
        [SerializeField] PaperDevice[] devices;
        [Tooltip("安装位置的预览线框。")]
        [SerializeField] PlacementPreview preview;
        WorkshopLayout layout;
        WorkshopLevel current;
        WorkshopGeometry geometry;
        WorkshopPlacement placement;
        WorkshopHud hud;
        public Action<WorkshopInput> CollectInput { private get; set; }
        public event Action Restarted;
        WorkshopTool selected;
        PlacementAim aim;
        WorkshopGear gear;
        bool paused, checkpoint, finished;
        ModuleDefinition swordModule;
        SwordPracticeTarget swordTarget;
        Action finish;
        Action<bool> pauseChanged;

        // The caller owns the character's assets and keeps them until the level is destroyed.
        public void Build(WorkshopHud display, WorkshopLayout stage, Action onFinish, Action<bool> onPause,
            CharacterAssets character)
        {
            hud = display;
            layout = stage;
            current = stage.Definition;
            finish = onFinish;
            pauseChanged = onPause;
            geometry = new WorkshopGeometry(stage);
            placement = new WorkshopPlacement(transform, windows, devices);
            motor.Bind(placement.Portals, character);
            swordModule = motor.Weapon;
            if (swordModule)
            {
                swordTarget = SwordPracticeTarget.Create(transform);
                motor.BindWeapon(swordModule, swordTarget);
            }
        }

        public void Begin()
        {
            checkpoint = false;
            finished = false;
            RenderQuality.SetMainLightShadowResolution(GameSettings.Current.shadowResolution);
            paused = false;
            PauseService.BeginSession();
            Pause(false);
            placement.Portals.Prepare(motor.Eyes);
            Restart();
        }

        void Restart()
        {
            placement.Clear(transform);
            preview.gameObject.SetActive(false);
            geometry.ResetBricks();
            gear = current.startingGear | (checkpoint ? current.supplyGear : WorkshopGear.None);
            selected = WorkshopTool.Gun;
            if (!WorkshopToolSpec.Owned(gear, 0))
                Cycle(1);
            motor.Equip(gear);
            Transform spawn = checkpoint ? layout.Checkpoint : layout.Spawn;
            Physics.SyncTransforms();
            motor.Spawn(spawn.position, spawn.eulerAngles.y, checkpoint ? 8 : -4);
            if (swordTarget) swordTarget.ResetAt(spawn, swordModule.PracticeDistance);
            Physics.SyncTransforms();
            Restarted?.Invoke();
            if (WorkshopToolSpec.Owned(gear, (int)selected))
                hud.Selected(selected);
            hud.Hint(checkpoint ? current.retryHint : current.entryHint, 6);
        }

        public void Resume() => Pause(false);
        public void TogglePause() => Pause(!paused);

        // PauseService handles time, audio, cursor and input. Pausing also opens the settings
        // sheet; the owner shows and hides it through pauseChanged.
        void Pause(bool value)
        {
            bool changed = value != paused;
            paused = value;
            PauseService.SetPaused(value);
            motor.StopInput(cancelActions: false);
            if (value)
            {
                preview.gameObject.SetActive(false);
            }
            hud.Hint("", 0);
            if (!changed)
                return;
            // The portal depth may have changed while the sheet was open.
            if (!value)
                placement.Portals.Prepare(motor.Eyes);
            pauseChanged?.Invoke(value);
        }

        void OnDisable()
        {
            if (motor) motor.CancelSwordAttack();
            paused = false;
            if (PauseService.InSession) PauseService.EndSession();
        }

        void Select(int i)
        {
            if (i < 0 || i > 2 || !WorkshopToolSpec.Owned(gear, i) || i == (int)selected)
                return;
            selected = (WorkshopTool)i;
            hud.Selected(selected);
        }

        void Cycle(int direction)
        {
            for (int n = 1; n <= 3; n++)
            {
                int next = ((int)selected + direction * n + 3) % 3;
                if (WorkshopToolSpec.Owned(gear, next))
                {
                    Select(next);
                    return;
                }
            }
        }

        void Update()
        {
            if (paused || !WorkshopInput.Read(out var input, motor.JetpackPowered))
                return;
            if (CollectInput != null)
                CollectInput(input);
            else
                ApplyInput(input);
        }

        public void ApplyInput(WorkshopInput input)
        {
            if (paused || finished) return;
            if (input.restart)
                checkpoint = false;
            if (input.restart || input.retry)
            {
                Restart();
                return;
            }
            motor.InputFrame(input);
            for (int i = 0; i < 3; i++)
                if ((input.selectMask & (1 << i)) != 0) Select(i);
            if (input.cycle != 0) Cycle(input.cycle);
            if (input.attack) motor.AttackWithSword();
            bool primary = input.primary, secondary = input.secondary;
            int slot = WorkshopToolSpec.For(selected).slot;
            if (selected == WorkshopTool.Gun && secondary)
                slot = 1;
            bool owned = WorkshopToolSpec.Owned(gear, (int)selected);
            aim = owned ? Aim(slot) : default;
            bool fire = primary || (selected == WorkshopTool.Gun && secondary);
            if (fire && owned)
            {
                if (aim.Valid)
                    placement.Install(slot, aim);
                else
                    hud.Hint(aim.reason, 1.3f);
            }
            else aim = AlternatePortal(aim);
            PaintAim();
        }

        PlacementAim Aim(int slot) => placement.Aim(motor.Eyes, motor.ToolOrigin, motor.Body, slot);

        PlacementAim AlternatePortal(PlacementAim currentAim)
        {
            if (selected != WorkshopTool.Gun || currentAim.Valid || !currentAim.mount.face) return currentAim;
            var other = placement.Check(currentAim.mount.face, currentAim.mount.Position, 1);
            return other.Valid ? other : currentAim;
        }

        void PaintAim()
        {
            preview.Show(motor.Eyes, selected, aim);
            hud.Paint(selected, gear, aim.Valid, placement.Portals.Open(0), placement.Portals.Open(1), motor.JetpackPowered, motor.JetpackHighThrust);
        }

        void FixedUpdate()
        {
            if (!isActiveAndEnabled || finished)
                return;
            bool wasGrounded = motor.Grounded;
            motor.Step();
            placement.ApplyDevices(motor.Body, geometry.Bodies);
            var at = motor.Body.position;
            if (at.y < layout.Spawn.position.y - 14)
            {
                Restart();
                return;
            }
            if (!checkpoint && layout.Supply && motor.Grounded && layout.Supply.Contains(at))
            {
                checkpoint = true;
                gear |= current.supplyGear;
                motor.Equip(gear);
                if (!WorkshopToolSpec.Owned(gear, (int)selected))
                    Cycle(1);
                hud.Hint(current.supplyHint, 7);
            }
            if (layout.Exit && wasGrounded && motor.Grounded && layout.Exit.Contains(at))
            {
                finished = true;
                motor.CancelSwordAttack();
                finish?.Invoke();
            }
        }

        void LateUpdate()
        {
            motor.Pose();
            if (!paused && !finished && hud && hud.isActiveAndEnabled)
            {
                aim = WorkshopToolSpec.Owned(gear, (int)selected)
                    ? AlternatePortal(Aim(WorkshopToolSpec.For(selected).slot)) : default;
                PaintAim();
            }
            placement.Portals.Draw(motor.Eyes);
        }

    }
}
