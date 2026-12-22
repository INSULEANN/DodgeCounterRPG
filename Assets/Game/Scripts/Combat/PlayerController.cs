using System;
using System.Collections;
using DodgeCounter.Core;
using DodgeCounter.Data;
using DodgeCounter.Presentation;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>
    /// The player character: HP, energy and the counterattack animation sequences.
    /// Damage is applied by callbacks fired at the skill's explicit hit timestamps (SkillData.hitTimes); the
    /// strike poses are scheduled to land on those same timestamps.
    /// </summary>
    public class PlayerController : AnimationController
    {
        public HealthSystem Health { get; private set; }
        public ResourcePool Energy { get; private set; }
        public StatusSet Statuses { get; } = new StatusSet();
        public PlayerDodgeController Dodge { get; private set; }

        public Vector3 HitPoint => Rig.Joint(Part.Body).position + Vector3.up * 0.8f;

        public void Init(int maxHp, int maxEnergy, int startEnergy)
        {
            Health = new HealthSystem(maxHp);
            Energy = new ResourcePool(maxEnergy, startEnergy);
            InitRig(CharacterBuilder.BuildPlayer(transform));
            Animator.breatheAmplitude = 0.025f;
            Animator.SetPose(PlayerPoses.Idle());
            Dodge = gameObject.AddComponent<PlayerDodgeController>();
            Dodge.Init(this);
        }

        public void ResetForEncounter(int maxHp, bool fullHeal, float healFraction)
        {
            if (fullHeal || Health.IsDead) Health.Reset(maxHp, maxHp);
            else Health.Heal(Mathf.RoundToInt(Health.Max * healFraction));
            Animator.breathe = true;
            Rig.SetAlpha(1f);
            ReturnToIdle(0.3f);
        }

        public void ReturnToIdle(float duration = 0.25f)
        {
            CharacterBuilder.SetTrails(Rig, false);
            PlaySequence(new Step(PlayerPoses.Idle(), duration, Ease.OutQuad));
        }

        public void PlayHurt(float knockback, bool heavy)
        {
            Dodge.CancelDodge();
            Rig.Flash(new Color(1f, 0.25f, 0.2f), 0.6f);
            Animator.Jitter(heavy ? 0.16f : 0.08f, heavy ? 0.12f : 0.06f);
            Animator.Squash(heavy ? 0.14f : 0.07f);
            Animator.Knockback(new Vector2(0f, -0.7f) * knockback);
            PlaySequence(new Step(PlayerPoses.Hurt(), 0.06f, Ease.OutQuad, heavy ? 0.25f : 0.14f),
                new Step(PlayerPoses.Idle(), 0.3f, Ease.OutQuad));
        }

        public void PlayDeath()
        {
            Dodge.CancelDodge();
            Animator.breathe = false;
            PlaySequence(new Step(PlayerPoses.Hurt(), 0.08f, Ease.OutQuad, 0.2f),
                new Step(PlayerPoses.Dead(), 0.7f, Ease.InQuad));
        }

        public void PlayVictory()
        {
            PlaySequence(new Step(PlayerPoses.Victory(), 0.5f, Ease.OutBack));
        }

        /// <summary>Runs a skill animation. onHit(i) fires exactly at skill.hitTimes[i] (combat time).</summary>
        public IEnumerator PerformSkill(SkillData skill, Action<int> onHit)
        {
            StopSequence();
            Dodge.CancelDodge();
            float elapsed = 0f;
            int hits = Mathf.Max(1, skill.hits);
            float firstHit = skill.HitTime(0);
            float end = Mathf.Max(skill.actionDuration, skill.HitTime(hits - 1) + 0.25f);

            CharacterBuilder.SetTrails(Rig, true);

            // Wind-up / approach, then a short strike motion that arrives exactly on the hit timestamp.
            switch (skill.style)
            {
                case PlayerAttackStyle.Heavy:
                    Animator.TweenTo(PlayerPoses.HeavyRaise(), Mathf.Max(0.05f, firstHit - 0.1f), Ease.OutCubic);
                    break;
                case PlayerAttackStyle.Breaker:
                    Animator.TweenTo(PlayerPoses.BashWindup(), Mathf.Max(0.05f, firstHit - 0.1f), Ease.OutCubic);
                    break;
                case PlayerAttackStyle.Counter:
                    Animator.TweenTo(PlayerPoses.Approach(0.4f, 2.5f), Mathf.Max(0.05f, firstHit - 0.08f), Ease.OutCubic);
                    break;
                default:
                    Animator.TweenTo(PlayerPoses.Approach(0.9f), Mathf.Max(0.05f, firstHit - 0.09f), Ease.OutCubic);
                    break;
            }

            for (int i = 0; i < hits; i++)
            {
                float hitTime = skill.HitTime(i);
                float strike = i == 0 ? (skill.style == PlayerAttackStyle.Counter ? 0.08f : skill.style == PlayerAttackStyle.Heavy || skill.style == PlayerAttackStyle.Breaker ? 0.1f : 0.09f)
                                      : Mathf.Min(0.08f, (hitTime - skill.HitTime(i - 1)) * 0.6f);

                while (elapsed < hitTime - strike) { yield return null; elapsed += Time.deltaTime; }

                PuppetPose strikePose;
                switch (skill.style)
                {
                    case PlayerAttackStyle.Heavy: strikePose = PlayerPoses.HeavySlam(); break;
                    case PlayerAttackStyle.Breaker: strikePose = PlayerPoses.BashImpact(); break;
                    case PlayerAttackStyle.Counter: strikePose = PlayerPoses.Thrust(); break;
                    default: strikePose = PlayerPoses.SlashThrough(2.7f, i % 2 == 0 ? 1f : -1f); break;
                }
                Animator.TweenTo(strikePose, strike, Ease.InQuad);

                while (elapsed < hitTime) { yield return null; elapsed += Time.deltaTime; }
                onHit?.Invoke(i);

                if (i < hits - 1 && (skill.style == PlayerAttackStyle.Flurry || skill.style == PlayerAttackStyle.Rend))
                {
                    float next = skill.HitTime(i + 1);
                    float gap = next - hitTime;
                    Animator.TweenTo(PlayerPoses.Approach(i % 2 == 0 ? 0.2f : 0.9f), gap * 0.4f, Ease.OutQuad);
                }
            }

            // Follow-through hold, then return home.
            float holdUntil = skill.HitTime(hits - 1) + 0.14f;
            while (elapsed < holdUntil) { yield return null; elapsed += Time.deltaTime; }
            float back = Mathf.Max(0.18f, end - elapsed);
            Animator.TweenTo(PlayerPoses.Idle(), back, Ease.InOutQuad);
            while (elapsed < end) { yield return null; elapsed += Time.deltaTime; }
            CharacterBuilder.SetTrails(Rig, false);
        }

        public IEnumerator PerformItem(Action onApply)
        {
            StopSequence();
            Animator.TweenTo(PlayerPoses.Drink(), 0.25f, Ease.OutQuad);
            yield return Wait(0.35f);
            onApply?.Invoke();
            yield return Wait(0.25f);
            Animator.TweenTo(PlayerPoses.Idle(), 0.3f, Ease.OutQuad);
            yield return Wait(0.3f);
        }
    }

    /// <summary>
    /// Dodge presentation. Called when the combo runner commits an input (StartDodge) and when it resolves
    /// the attack (OnResolved). It never decides success - that is DodgeEvaluator's job.
    /// </summary>
    public class PlayerDodgeController : MonoBehaviour
    {
        private PlayerController player;
        private Coroutine routine;

        public bool IsDodging { get; private set; }
        public DodgeDirection CurrentDirection { get; private set; }

        public void Init(PlayerController owner) => player = owner;

        public void StartDodge(DodgeEvaluation commit)
        {
            if (routine != null) StopCoroutine(routine);
            player.StopSequence();
            IsDodging = true;
            CurrentDirection = commit.Input;
            CharacterBuilder.SetTrails(player.Rig, true);
            // Pressing toward the fist is a parry attempt: the player steps in with the sword instead of slipping away.
            if (commit.IsParryAttempt)
                player.Animator.TweenTo(PlayerPoses.Parry(commit.Input, false), 0.06f, Ease.OutCubic);
            else
                player.Animator.TweenTo(PlayerPoses.Dodge(commit.Input, false), 0.08f, Ease.OutCubic);
            // A too-early dodge visibly whiffs: the player returns before the hit lands.
            if (commit.Result == DodgeResult.FailEarly) routine = StartCoroutine(ReturnAfter(0.3f, 0.2f));
        }

        public void OnResolved(DodgeEvaluation eval)
        {
            if (!eval.IsSuccess) return; // PlayerController.PlayHurt handles failures
            if (eval.Result == DodgeResult.FeintRead) return;
            if (routine != null) StopCoroutine(routine);
            if (eval.Result == DodgeResult.Parry)
            {
                player.Animator.TweenTo(PlayerPoses.Parry(eval.Input, true), 0.05f, Ease.OutBack);
                routine = StartCoroutine(ReturnAfter(0.25f, 0.22f));
                return;
            }
            if (eval.Result == DodgeResult.Perfect)
                player.Animator.TweenTo(PlayerPoses.Dodge(eval.Input, true), 0.06f, Ease.OutBack);
            routine = StartCoroutine(ReturnAfter(eval.Result == DodgeResult.Perfect ? 0.22f : 0.15f, 0.2f));
        }

        public void CancelDodge()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            IsDodging = false;
            CharacterBuilder.SetTrails(player.Rig, false);
        }

        private IEnumerator ReturnAfter(float hold, float back)
        {
            yield return AnimationController.Wait(hold);
            player.Animator.TweenTo(PlayerPoses.Idle(), back, Ease.InOutQuad);
            yield return AnimationController.Wait(back);
            CharacterBuilder.SetTrails(player.Rig, false);
            IsDodging = false;
            routine = null;
        }
    }
}
