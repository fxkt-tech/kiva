using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kiva.Core;
using Kiva.Lobby;
using Kiva.Workshop;
using Object = UnityEngine.Object;

namespace Kiva.Player
{
    internal sealed class VermilionSword
    {
        const string VoicePath = "Vermilion/Voices/Chinese/chr_0009_azrila_combat_attack_last_0";
        const float DrawVisible = .228f, SheatheHidden = 1.6f;
        const float BladeTrailLeadTime = .13f;
        const float AuthoredWalkSpeed = 1.08f;
        enum Transition { None, Draw, Sheathe }
        enum AirAttack { None, Start, Fall, Land }
        // Times in the source clips, from the original right weapon socket's swing.
        static readonly (float swing, float contactEnd, float chain, float move)[] Strikes = {
            (.43f, .65f, .83f, 1.06f),
            (.27f, .43f, .63f, .96f),
            (.64f, .84f, 1.10f, 1.34f),
            (.72f, .92f, 1.28f, 1.28f),
            (.36f, .65f, 1.12f, 1.12f)
        };
        static readonly float[][] StrikeSteps = {
            new[] { .2874f, .6574f, 2.5308f },
            new[] { .5839f, 2.5303f },
            new[] { .5035f, .7219f, 2.6208f },
            new[] { .7583f, 1.925f, 2.9925f },
            new[] { .0911f, .5372f, 2.7973f }
        };
        // The original IK_Weapon_R_001 offset retargeted into the imported wrist's frame.
        readonly (float swing, float contactEnd, float chain, float move)[] timings;
        readonly (float windup, float airContact, float landingContact, float landingControl) airTiming;
        readonly int comboLength;
        readonly Vector2 bladeReach;
        readonly bool twoHanded;
        readonly VermilionMotion motion;
        readonly AnimationClip[] attacks;
        readonly AnimationClip idle, draw, sheathe, stopLeft, stopRight;
        readonly bool authoredLocomotion;
        readonly AnimationClip airStart, airLoop, airLand;
        readonly float drawVisible, sheatheHidden;
        // Clockwise starting at forward. The source controller reuses diagonals for lateral combat movement.
        readonly AnimationClip[] walks;
        readonly Transform model;
        readonly Transform owner;
        readonly (GameObject windup, GameObject swing, GameObject weapon, GameObject hit)[] attackVisuals;
        readonly GameObject airTrail, airImpact, airHit;
        readonly AudioClip airSwingSound, airLandSound, airHitSound, sharedImpact;
        TrailRenderer activeBladeTrail;
        readonly AudioSource effects, foley, voice;
        readonly AudioClip[] swings, cloth, impacts, voices;
        readonly Transform leftShoulder, leftElbow, leftHand;
        SwordPracticeTarget target;
        int strike = -1, voiceIndex;
        float elapsed;
        AirAttack airAttack;
        float airTime;
        float transitionTime, idleTime, walkPhase, stopTime;
        Transition transition;
        AnimationClip stop;
        bool selected, moving, lastFootRight;
        int attackAfterDraw = -1;
        bool queued, hit, posing, hasPreviousBlade;
        Vector3 previousHeel, previousTip;

        public bool AirAttacking => airAttack != AirAttack.None;
        public bool AirWindingUp => airAttack == AirAttack.Start && airTime < airTiming.windup;
        public bool SuspendsAirWindup => !authoredLocomotion;
        public bool Diving => AirAttacking && airAttack != AirAttack.Land && !AirWindingUp;
        public bool Attacking => strike >= 0 || AirAttacking;
        public bool LocksMovement => AirAttacking ? airAttack != AirAttack.Land || airTime < airTiming.landingControl :
            strike >= 0 && (queued || elapsed < timings[strike].move);
        public bool Showing => selected || transition == Transition.Sheathe;

        public static VermilionSword Load(Transform root, VermilionMotion motion, PlayerAudio audio, MechDefinition profile = null)
        {
            var definition = profile ? profile.Sword : Resources.Load<ModuleDefinition>(ModuleDefinition.SunderedPrincePath);
            if (!definition || definition.ModelParts.Length == 0 || !definition.ModelParts[0]) return null;
            var joints = root.GetComponentsInChildren<Transform>(true);
            var wrist = Array.Find(joints, joint => joint.name == "手首.R");
            if (!wrist) return null;
            string folder = profile ? profile.AssetFolder : "Vermilion";
            string prefix = profile ? profile.ActionPrefix : "a_actor_azrila_";
            bool custom = profile && profile.SwordStrikeTimings.Length > 0;
            var settings = custom
                ? Array.ConvertAll(profile.SwordStrikeTimings, t => (swing: t.x, contactEnd: t.y, chain: t.z, move: t.w))
                : Strikes;
            int combo = custom ? settings.Length : settings.Length - 1;
            if (custom && profile.SwordDashTiming.y > 0)
            {
                var dash = profile.SwordDashTiming;
                Array.Resize(ref settings, combo + 1);
                settings[combo] = (dash.x, dash.y, dash.z, dash.w);
            }
            var attacks = new AnimationClip[settings.Length];
            for (int i = 0; i < combo; i++)
            {
                attacks[i] = Resources.Load<AnimationClip>($"{folder}/Actions/{prefix}battle_attack_{i + 1:00}");
                if (!attacks[i] || attacks[i].length < settings[i].contactEnd) return null;
            }
            if (combo < attacks.Length)
            {
                attacks[combo] = Resources.Load<AnimationClip>($"{folder}/Actions/{prefix}battle_dash_attack");
                if (attacks[combo] && attacks[combo].length < settings[combo].contactEnd) attacks[combo] = null;
            }
            return new VermilionSword(root.parent, wrist, definition, joints, motion, audio, attacks, profile, settings, combo);
        }

        VermilionSword(Transform owner, Transform wrist, ModuleDefinition definition, Transform[] joints,
            VermilionMotion motion, PlayerAudio audio, AnimationClip[] attacks, MechDefinition profile,
            (float swing, float contactEnd, float chain, float move)[] timings, int comboLength)
        {
            this.owner = owner;
            this.motion = motion;
            this.attacks = attacks;
            this.timings = timings;
            this.comboLength = comboLength;
            var air = profile ? profile.SwordAirTiming : default;
            airTiming = air.w > 0 ? (air.x, air.y, air.z, air.w) : (.60f, .64f, .36f, .48f);
            bladeReach = definition.BladeReach;
            twoHanded = definition.TwoHanded;
            authoredLocomotion = profile;
            string folder = profile ? profile.AssetFolder : "Vermilion";
            string prefix = profile ? profile.ActionPrefix : "a_actor_azrila_";
            string motions = folder + (profile ? "/Actions/" : "/SwordMotion/");
            AnimationClip LoadMotion(string name) => Resources.Load<AnimationClip>(motions + name);
            string gaits = profile ? folder + "/Locomotion/" : motions;
            AnimationClip LoadGait(string name) => Resources.Load<AnimationClip>(gaits + name);
            idle = LoadMotion(prefix + "battle_loop");
            draw = LoadMotion(prefix + "idle_to_battle");
            sheathe = LoadMotion(prefix + "battle_to_idle");
            drawVisible = VisibleMarker(draw, DrawVisible);
            sheatheHidden = VisibleMarker(sheathe, SheatheHidden);
            stopLeft = LoadGait(prefix + "battle_walk_stop_l");
            stopRight = LoadGait(prefix + "battle_walk_stop_r");
            airStart = Resources.Load<AnimationClip>(folder + "/Actions/" + prefix + "battle_air_atk_start");
            airLoop = Resources.Load<AnimationClip>(folder + "/Actions/" + prefix + "battle_air_atk_loop");
            airLand = Resources.Load<AnimationClip>(folder + "/Actions/" + prefix + "battle_air_atk_end");
            walks = Array.ConvertAll(VermilionMotion.WalkDirections, direction => LoadGait("a_actor_lady_battle_walk_loop_" + direction));
            model = definition.AttachSword(wrist, VermilionBird.ModelLayer);
            motion.TrackWeapon(model, walks[0] ? walks[0] : idle);
            model.gameObject.SetActive(false);
            leftShoulder = Array.Find(joints, joint => joint.name == "腕.L");
            leftElbow = Array.Find(joints, joint => joint.name == "ひじ.L");
            leftHand = Array.Find(joints, joint => joint.name == "手首.L");
            effects = audio.CreateSfxSource(wrist.gameObject);
            foley = audio.CreateSfxSource(wrist.gameObject);
            foley.volume = .25f;
            voice = AudioManager.Instance.CreateCharacterVoice(wrist.gameObject);
            swings = LoadEffects(folder, "Swing", attacks.Length);
            cloth = LoadEffects(folder, "Foley", attacks.Length);
            impacts = LoadEffects(folder, "Impact", attacks.Length);
            GameObject LoadVisual(string name) => Resources.Load<GameObject>(folder + "/AttackVisuals/" + name);
            attackVisuals = new (GameObject, GameObject, GameObject, GameObject)[attacks.Length];
            for (int i = 0; i < attackVisuals.Length; i++)
            {
                var path = i == comboLength ? "Dash" : $"Attack{i + 1}";
                attackVisuals[i] = (LoadVisual(path + "/Windup"), LoadVisual(path + "/Swing"),
                    LoadVisual(path + "/Weapon"), LoadVisual(path + "/Hit"));
            }
            airTrail = LoadVisual("Plunge/Trail");
            airImpact = LoadVisual("Plunge/Impact");
            airHit = LoadVisual("Plunge/Hit");
            airSwingSound = Resources.Load<AudioClip>(folder + "/AttackAudio/AirSwing");
            airLandSound = Resources.Load<AudioClip>(folder + "/AttackAudio/AirLand");
            airHitSound = Resources.Load<AudioClip>(folder + "/AttackAudio/AirHit");
            sharedImpact = Resources.Load<AudioClip>(folder + "/AttackAudio/SharedImpact");
            voices = profile ? Resources.LoadAll<AudioClip>(folder + "/AttackAudio/Finisher") :
                new[] { Resources.Load<AudioClip>(VoicePath + "1"), Resources.Load<AudioClip>(VoicePath + "2") };
        }

        static AudioClip[] LoadEffects(string folder, string kind, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < clips.Length; i++)
                clips[i] = Resources.Load<AudioClip>($"{folder}/AttackAudio/{kind}{i + 1}");
            return clips;
        }

        public void Select(bool active, SwordPracticeTarget practice)
        {
            target = active ? practice : null;
            if (active == selected) return;
            bool wasVisible = model.gameObject.activeSelf;
            selected = active;
            CancelPose();
            if (active && draw)
            {
                transition = Transition.Draw;
                model.gameObject.SetActive(wasVisible);
            }
            else if (!active && wasVisible && sheathe)
            {
                transition = Transition.Sheathe;
                model.gameObject.SetActive(true);
            }
        }

        public void Press(bool rush)
        {
            if (!selected) return;
            if (AirAttacking)
            {
                if (LocksMovement) return;
                FinishAirAttack();
            }
            int openingStrike = rush && comboLength < attacks.Length && attacks[comboLength] ? comboLength : 0;
            if (transition == Transition.Draw)
            {
                attackAfterDraw = openingStrike;
                return;
            }
            if (!Attacking) Start(openingStrike);
            else if (strike < comboLength - 1) queued = true;
            else if (elapsed >= timings[strike].chain) Start(openingStrike);
        }

        public bool PressAir()
        {
            if (!selected || AirAttacking || !airStart || !airLoop || !airLand) return false;
            CancelPose();
            airAttack = AirAttack.Start;
            return true;
        }

        void Start(int index)
        {
            StopBladeTrail();
            strike = index;
            elapsed = 0;
            queued = hit = hasPreviousBlade = false;
            moving = false;
            stop = null;
            idleTime = 0;
        }

        public void Cancel()
        {
            CancelPose();
            effects.Stop();
            foley.Stop();
            voice.Stop();
        }

        public void CancelPose()
        {
            StopBladeTrail();
            strike = -1;
            elapsed = 0;
            airAttack = AirAttack.None;
            airTime = 0;
            queued = hit = hasPreviousBlade = false;
            attackAfterDraw = -1;
            moving = lastFootRight = false;
            transition = Transition.None;
            transitionTime = idleTime = walkPhase = stopTime = 0;
            stop = null;
            model.gameObject.SetActive(selected);
            EndPose();
        }

        void EndPose()
        {
            if (posing) motion.EndCombat();
            posing = false;
        }

        public bool Pose(bool grounded, Vector3 localVelocity, float dt, RaycastHit ground,
            bool walking = false, bool moveRequested = false)
        {
            if (!Showing) return false;
            var velocity = new Vector2(localVelocity.x, localVelocity.z);
            bool movingOnPurpose = (!authoredLocomotion || moveRequested) && velocity.sqrMagnitude > .29f * .29f;
            if (AirAttacking && SampleAirAttack(grounded, movingOnPurpose, dt, ground)) return true;
            if (!grounded)
            {
                if (Attacking || posing || transition != Transition.None) CancelPose();
                return false;
            }
            if (transition != Transition.None)
                return SampleTransition(movingOnPurpose, dt);
            if (Attacking && !LocksMovement && movingOnPurpose)
            {
                StopBladeTrail();
                strike = -1;
                EndPose();
            }
            if (!Attacking)
            {
                if (motion.NeedsLanding && (authoredLocomotion || !motion.CanLeaveLanding ||
                    velocity.sqrMagnitude < .29f * .29f)) return false;
                return SampleStance(velocity, dt, walking);
            }
            if (dt <= 0) return true;

            int index = strike;
            var timing = timings[index];
            var visual = attackVisuals[index];
            float previousTime = elapsed;
            elapsed = Mathf.Min(attacks[index].length, elapsed + dt);
            var step = Footfall.None;
            if (timings == Strikes)
                foreach (float marker in StrikeSteps[index])
                    if (Crossed(previousTime, elapsed, marker)) step = Footfall.Walk;
            if (authoredLocomotion)
                step = motion.SampleFootfalls(attacks[index], previousTime, elapsed, syncLandingToPhysics: false);
            SamplePose(attacks[index], elapsed, dt, step);

            if (previousTime == 0)
            {
                // The authored Wwise clips include the buildup before the blade passes.
                if (swings[index]) effects.PlayOneShot(swings[index], .53f);
                if (cloth[index]) foley.PlayOneShot(cloth[index]);
                PlayWorldVisual(visual.windup, owner.position, owner.rotation);
            }
            float trailStart = timing.swing - BladeTrailLeadTime;
            if (trailStart <= 0 ? previousTime == 0 : Crossed(previousTime, elapsed, trailStart))
                PlayBladeTrail(visual.weapon);
            if (Crossed(previousTime, elapsed, timing.swing))
            {
                PlayWorldVisual(visual.swing, owner.position, owner.rotation);
                if (index == comboLength - 1 && voices.Length > 0)
                {
                    var line = voices[voiceIndex];
                    voiceIndex = (voiceIndex + 1) % voices.Length;
                    if (line) voice.PlayOneShot(line, .9f);
                }
            }

            // Sweep the moving blade only across the strike window. A single stroke can hit once.
            if (SweepBlade(elapsed >= timing.swing && previousTime <= timing.contactEnd, out var contact))
            {
                var sound = impacts[index] ? impacts[index] : sharedImpact;
                if (sound) effects.PlayOneShot(sound, .53f);
                PlayWorldVisual(visual.hit, contact, owner.rotation);
            }
            if (Crossed(previousTime, elapsed, timing.contactEnd)) StopBladeTrail();

            if (queued && elapsed >= timing.chain) Start(index + 1);
            else if (elapsed >= attacks[index].length)
            {
                StopBladeTrail();
                strike = -1;
                EndPose();
            }
            return true;
        }

        bool SampleAirAttack(bool grounded, bool movingOnPurpose, float dt, RaycastHit ground)
        {
            if (airAttack == AirAttack.Land &&
                (!grounded || (!LocksMovement && movingOnPurpose)))
            {
                FinishAirAttack();
                return false;
            }
            if (grounded && airAttack != AirAttack.Land)
            {
                StopBladeTrail();
                airAttack = AirAttack.Land;
                airTime = 0;
                if (airLandSound) effects.PlayOneShot(airLandSound, .53f);
                if (ground.collider)
                    PlayWorldVisual(airImpact, ground.point,
                        Quaternion.FromToRotation(Vector3.up, ground.normal) * owner.rotation);
            }
            var clip = airAttack switch
            {
                AirAttack.Start => airStart,
                AirAttack.Fall => airLoop,
                _ => airLand
            };
            float previous = airTime;
            airTime = airAttack == AirAttack.Fall
                ? Mathf.Repeat(airTime + dt, clip.length)
                : Mathf.Min(clip.length, airTime + dt);
            var footfall = authoredLocomotion && airAttack == AirAttack.Land
                ? motion.SampleFootfalls(clip, previous, airTime) : Footfall.None;
            SamplePose(clip, airTime, dt, footfall);
            if (airAttack == AirAttack.Start && Crossed(previous, airTime, airTiming.windup))
            {
                PlayBladeTrail(airTrail);
                if (airSwingSound) effects.PlayOneShot(airSwingSound, .53f);
            }
            if (SweepBlade(airAttack == AirAttack.Fall ||
                (airAttack == AirAttack.Start && airTime >= airTiming.airContact) ||
                (airAttack == AirAttack.Land && previous < airTiming.landingContact &&
                 (!authoredLocomotion || airTime >= airTiming.airContact)), out var impact))
            {
                var sound = airHitSound ? airHitSound : sharedImpact;
                if (sound) effects.PlayOneShot(sound, .53f);
                PlayWorldVisual(airHit, impact, owner.rotation);
            }

            if (airTime >= clip.length)
            {
                if (airAttack == AirAttack.Start)
                {
                    airAttack = AirAttack.Fall;
                    airTime = 0;
                }
                else FinishAirAttack();
            }
            return true;
        }

        void FinishAirAttack()
        {
            StopBladeTrail();
            airAttack = AirAttack.None;
            airTime = 0;
            EndPose();
        }

        void PlayBladeTrail(GameObject prefab)
        {
            StopBladeTrail();
            if (prefab)
                activeBladeTrail = Object.Instantiate(prefab, model, false).GetComponent<TrailRenderer>();
        }

        void StopBladeTrail()
        {
            if (!activeBladeTrail) return;
            activeBladeTrail.emitting = false;
            Object.Destroy(activeBladeTrail.gameObject, activeBladeTrail.time);
            activeBladeTrail = null;
        }

        void PlayWorldVisual(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!prefab) return;
            // Effect prefabs control their own playback and lifetime.
            var effect = Object.Instantiate(prefab, position, rotation);
            if (effect.scene != owner.gameObject.scene)
                SceneManager.MoveGameObjectToScene(effect, owner.gameObject.scene);
        }

        bool SweepBlade(bool contact, out Vector3 point)
        {
            var heel = model.TransformPoint(Vector3.forward * bladeReach.x);
            var tip = model.TransformPoint(Vector3.forward * bladeReach.y);
            point = default;
            bool struck = contact && !hit && target &&
                target.Strike(hasPreviousBlade ? previousHeel : heel, hasPreviousBlade ? previousTip : tip, heel, tip, out point);
            hit |= struck;
            previousHeel = heel;
            previousTip = tip;
            hasPreviousBlade = true;
            return struck;
        }

        bool SampleTransition(bool walking, float dt)
        {
            bool drawing = transition == Transition.Draw;
            var clip = drawing ? draw : sheathe;
            float end = clip.length;
            float previous = transitionTime;
            transitionTime = Mathf.Min(end, transitionTime + dt);
            if (drawing && transitionTime >= drawVisible) model.gameObject.SetActive(true);
            if (!drawing && transitionTime >= sheatheHidden) model.gameObject.SetActive(false);
            bool footstep = drawing
                ? Crossed(previous, transitionTime, .295f) || Crossed(previous, transitionTime, 1.483f) ||
                  Crossed(previous, transitionTime, 2.389f) || Crossed(previous, transitionTime, 2.714f)
                : Crossed(previous, transitionTime, .061f) || Crossed(previous, transitionTime, .136f);
            var step = authoredLocomotion ? motion.SampleFootfalls(clip, previous, transitionTime) :
                footstep ? Footfall.Walk : Footfall.None;
            SamplePose(clip, transitionTime, dt, step);
            bool canMove = walking && transitionTime >= (drawing ? drawVisible : sheatheHidden);
            bool canAttack = drawing && attackAfterDraw >= 0 && transitionTime >= drawVisible;
            if (transitionTime < end && !canMove && !canAttack)
                return true;
            model.gameObject.SetActive(selected);
            transition = Transition.None;
            transitionTime = 0;
            EndPose();
            if (attackAfterDraw >= 0)
            {
                Start(attackAfterDraw);
                attackAfterDraw = -1;
            }
            return true;
        }

        float VisibleMarker(AnimationClip clip, float fallback)
        {
            if (authoredLocomotion && clip)
                foreach (var marker in clip.events)
                    if (marker.functionName == "WeaponVisible") return marker.time;
            return fallback;
        }

        bool SampleStance(Vector2 velocity, float dt, bool walking)
        {
            float speed = velocity.magnitude;
            float angle = Mathf.Repeat(Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg + 30, 360);
            int direction = Mathf.Min(walks.Length - 1, (int)(angle / 60));
            if ((authoredLocomotion || speed > .18f) && motion.SampleArmedGait(speed, dt, !walks[0], walking, direction))
            {
                moving = false;
                stop = null;
                idleTime = 0;
                posing = true;
                AlignOffHand();
                return true;
            }
            if (speed > (moving ? .18f : .29f))
            {
                var clip = walks[direction] ? walks[direction] : walks[0];
                if (!clip)
                {
                    EndPose();
                    return false;
                }
                moving = true;
                stop = null;
                float endPhase = walkPhase + dt * speed / (AuthoredWalkSpeed * clip.length);
                // The source clips contact on right and left at .413/1.080 or .267/.933 seconds.
                float right = direction >= 2 && direction <= 4 ? .20f : .31f;
                bool rightStep = Crossed(walkPhase, endPhase, right + (walkPhase >= right ? 1 : 0));
                float left = right + .5f;
                bool leftStep = Crossed(walkPhase, endPhase, left + (walkPhase >= left ? 1 : 0));
                if (rightStep || leftStep) lastFootRight = rightStep && (!leftStep || walkPhase >= right);
                walkPhase = Mathf.Repeat(endPhase, 1);
                SamplePose(clip, walkPhase * clip.length, dt, rightStep || leftStep ? Footfall.Walk : Footfall.None);
                return true;
            }
            if (moving)
            {
                moving = false;
                stop = lastFootRight ? stopLeft : stopRight;
                stopTime = idleTime = 0;
            }
            if (stop)
            {
                float previous = stopTime;
                stopTime = Mathf.Min(stop.length, stopTime + dt);
                bool footstep = Crossed(previous, stopTime, .31f) || Crossed(previous, stopTime, .852f);
                SamplePose(stop, stopTime, dt, footstep ? Footfall.Walk : Footfall.None);
                if (stopTime >= stop.length) stop = null;
                return true;
            }
            if (idle) idleTime = Mathf.Repeat(idleTime + dt, idle.length);
            SamplePose(idle ? idle : attacks[0], idleTime, dt);
            return true;
        }

        static bool Crossed(float start, float end, float marker) => start < marker && end >= marker;

        void SamplePose(AnimationClip clip, float time, float dt, Footfall step = Footfall.None)
        {
            motion.SampleCombat(clip, time, dt, step, Attacking);
            posing = true;
            if (model.gameObject.activeSelf) AlignOffHand();
        }

        void AlignOffHand()
        {
            if (!twoHanded || !leftHand || !leftElbow || !leftShoulder) return;
            var handOnSword = model.InverseTransformPoint(leftHand.position);
            float weight = 1 - Mathf.InverseLerp(.07f, .19f, new Vector2(handOnSword.x, handOnSword.y).magnitude);
            if (weight <= 0 || handOnSword.z < -.53f || handOnSword.z > -.07f) return;
            // Only guide already-authored grips. The one-handed portions retain their original poses.
            var grip = model.TransformPoint(new Vector3(0, 0, Mathf.Clamp(handOnSword.z, -.39f, -.14f)));
            var goal = Vector3.Lerp(leftHand.position, grip, weight * .8f);
            var elbow = leftElbow.position;
            var shoulder = leftShoulder.position;
            float upper = Vector3.Distance(shoulder, elbow), lower = Vector3.Distance(elbow, leftHand.position);
            var axis = (goal - shoulder).normalized;
            float distance = Mathf.Clamp(Vector3.Distance(shoulder, goal), Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            var bend = Vector3.ProjectOnPlane(elbow - shoulder, axis).normalized;
            if (bend.sqrMagnitude < .5f) return;
            float along = (upper * upper - lower * lower + distance * distance) / (2 * distance);
            var nextElbow = shoulder + axis * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            var handRotation = leftHand.rotation;
            leftShoulder.rotation = Quaternion.FromToRotation(elbow - shoulder, nextElbow - shoulder) * leftShoulder.rotation;
            leftElbow.rotation = Quaternion.FromToRotation(leftHand.position - leftElbow.position,
                shoulder + axis * distance - leftElbow.position) * leftElbow.rotation;
            leftHand.rotation = handRotation;
        }
    }
}
