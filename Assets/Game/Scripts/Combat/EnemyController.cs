using DodgeCounter.Core;
using DodgeCounter.Data;
using DodgeCounter.Presentation;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>
    /// The enemy in the scene: stats + puppet animation.
    /// Attack animation is SAMPLED from combat time every frame (SampleAttack), using the spec's explicit telegraph
    /// and impact timestamps, so the strike pose is always reached exactly at the gameplay impact moment.
    /// </summary>
    public class EnemyController : AnimationController
    {
        public EnemyData Data { get; private set; }
        public HealthSystem Health { get; private set; }
        public StaggerSystem Stagger { get; private set; }
        public StatusSet Statuses { get; } = new StatusSet();
        /// <summary>0 = opening phase, n = EnemyData.phases[n - 1] is active.</summary>
        public int PhaseIndex { get; private set; }
        public EnemyPhase CurrentPhase => PhaseIndex > 0 && PhaseIndex <= Data.phases.Count ? Data.phases[PhaseIndex - 1] : null;
        /// <summary>HP has crossed into a phase that has not started yet.</summary>
        public bool PhasePending => !Health.IsDead && Data.PhaseCountAt(Health.Fraction) > PhaseIndex;

        private AttackSpec spec;
        private AttackType attackType;
        private double attackStart;
        private bool attackDriving;
        private PuppetPose attackFrom;
        private readonly PuppetPose sampled = new PuppetPose();
        private Part[] glowParts = new Part[0];
        private SpriteRenderer aura;
        private Color auraColor;

        public Vector3 HitPoint => Rig.Joint(Part.Body).position + Vector3.up * 1.0f * transform.lossyScale.y;
        public Vector3 HeadPoint => Rig.Joint(Part.Head).position + Vector3.up * 0.5f;

        public void Init(EnemyData data, DifficultySettings difficulty, float hpScale = 1f)
        {
            Data = data;
            int hp = Mathf.Max(1, Mathf.RoundToInt(data.maxHp * hpScale * (difficulty != null ? difficulty.enemyHpMultiplier : 1f)));
            Health = new HealthSystem(hp);
            Stagger = new StaggerSystem(data.maxStagger);
            InitRig(CharacterBuilder.BuildEnemy(transform, data));
            Animator.breatheAmplitude = 0.05f;
            Animator.SetPose(EnemyPoses.Recovery());
            PlaySequence(new Step(EnemyPoses.Idle(), 0.6f, Ease.OutBack));
        }

        // ---------------- Phases ----------------

        /// <summary>Starts every phase the current HP has reached and returns the active one.</summary>
        public EnemyPhase AdvancePhase()
        {
            PhaseIndex = Data.PhaseCountAt(Health.Fraction);
            var phase = CurrentPhase;
            if (phase != null) SetAura(phase.auraColor);
            return phase;
        }

        public void PlayRoar(float duration)
        {
            Rig.Flash(CurrentPhase != null ? CurrentPhase.auraColor : Color.white, 1f);
            Animator.Squash(0.18f);
            PlaySequence(
                new Step(EnemyPoses.Recovery(), duration * 0.25f, Ease.OutQuad),
                new Step(EnemyPoses.Roar(), duration * 0.12f, Ease.OutBack, duration * 0.4f),
                new Step(EnemyPoses.Idle(), duration * 0.2f, Ease.OutQuad));
        }

        private void SetAura(Color color)
        {
            auraColor = color;
            if (aura != null) return;
            aura = new GameObject("PhaseAura").AddComponent<SpriteRenderer>();
            aura.transform.SetParent(transform, false);
            aura.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            aura.sprite = ProceduralSprites.SoftCircle;
            aura.sortingOrder = 40; // behind the character, in front of the background
        }

        private void Update()
        {
            if (aura == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5f);
            var c = auraColor;
            c.a = Health.IsDead ? Mathf.MoveTowards(aura.color.a, 0f, Time.deltaTime) : 0.4f + 0.18f * pulse;
            aura.color = c;
            float s = 7f + 0.6f * pulse;
            aura.transform.localScale = new Vector3(s, s * 1.15f, 1f);
        }

        // ---------------- Attack timeline ----------------

        public void BeginAttack(AttackSpec attack, double startTime)
        {
            StopSequence();
            spec = attack;
            attackType = attack.Source is AttackData data ? data.attackType : AttackType.RightPunch;
            attackStart = startTime;
            attackFrom = Animator.CurrentPose.Clone();
            attackDriving = true;
            glowParts = EnemyPoses.TelegraphParts(attackType);
        }

        /// <summary>Strike motion length: the fist travels during the final part before impact.</summary>
        private float StrikeLead => Mathf.Min(0.11f, (float)spec.Telegraph * 0.3f);

        /// <summary>Call every frame while the attack is unresolved, with the combo runner's current time.</summary>
        public void SampleAttack(double combatTime)
        {
            if (!attackDriving || spec == null) return;
            float t = (float)(combatTime - attackStart);
            float telegraph = (float)spec.Telegraph;
            float impact = (float)spec.Impact;
            float lead = StrikeLead;
            float windupDone = Mathf.Max(0.05f, Mathf.Min(telegraph, impact - lead));
            bool held = impact - telegraph > 0.05f;

            PuppetPose windup = EnemyPoses.Windup(attackType);
            float tremble = 0f;

            bool faking = attackType.IsSwitch() && t < windupDone * AttackTypeInfo.SwitchPoint;
            if (faking)
            {
                float k = Easing.Apply(Ease.OutQuad, t / (windupDone * AttackTypeInfo.SwitchPoint));
                PuppetPose.Lerp(attackFrom, EnemyPoses.FakeWindup(attackType), k, sampled);
            }
            else if (attackType.IsSwitch() && t < windupDone)
            {
                float k = (t / windupDone - AttackTypeInfo.SwitchPoint) / (1f - AttackTypeInfo.SwitchPoint);
                // The swap itself is quick, then the real fist stays visibly cocked.
                PuppetPose.Lerp(EnemyPoses.FakeWindup(attackType), windup, Easing.Apply(Ease.OutCubic, k * 1.8f), sampled);
            }
            else if (t < windupDone)
            {
                float k = Easing.Apply(Ease.InOutQuad, t / windupDone);
                PuppetPose.Lerp(attackFrom, windup, k, sampled);
            }
            else if (t < impact - lead)
            {
                PuppetPose.Lerp(windup, windup, 0f, sampled);
                if (held) tremble = 0.6f + 0.6f * Mathf.Clamp01((t - windupDone) / Mathf.Max(0.01f, impact - lead - windupDone));
            }
            else if (t < impact)
            {
                float k = Easing.Apply(Ease.InQuad, (t - (impact - lead)) / lead);
                PuppetPose.Lerp(windup, EnemyPoses.Strike(attackType), k, sampled);
            }
            else
            {
                PuppetPose.Lerp(EnemyPoses.Strike(attackType), EnemyPoses.Overextend(attackType), Mathf.Clamp01((t - impact) / 0.3f) * 0.35f, sampled);
            }

            Animator.Drive(sampled);
            Animator.SetTremble(tremble);

            // Telegraph glow ramps up through the wind-up (heavy attacks glow red).
            float glow = Mathf.Clamp01(t / Mathf.Max(0.05f, telegraph)) * (spec.Heavy || attackType.IsSwitch() || attackType == AttackType.VenomJab ? 0.9f : 0.45f);
            if (t >= impact || faking) glow = 0f; // the fake fist never glows
            Color glowColor = attackType == AttackType.VenomJab ? new Color(0.3f, 1f, 0.35f) : attackType.IsSwitch() ? new Color(1f, 0.6f, 0.05f) : spec.Heavy ? new Color(1f, 0.25f, 0.1f) : new Color(1f, 0.95f, 0.75f);
            foreach (var p in glowParts) Rig.SetGlow(p, glowColor, glow);
            CharacterBuilder.SetTrails(Rig, t >= impact - lead && t < impact + 0.2f && attackType != AttackType.Feint);
        }

        /// <summary>The attack has been resolved by the combo runner.</summary>
        public void ResolveAttack(bool dodged, float recovery)
        {
            attackDriving = false;
            Animator.ReleaseDrive();
            Animator.SetTremble(0f);
            Rig.ClearGlows();
            CharacterBuilder.SetTrails(Rig, false);

            float rec = Mathf.Max(0.15f, recovery);
            if (attackType == AttackType.Feint)
            {
                PlaySequence(new Step(EnemyPoses.Idle(), rec * 0.8f, Ease.OutQuad));
                return;
            }
            if (dodged)
            {
                PlaySequence(
                    new Step(EnemyPoses.Overextend(attackType), 0.1f, Ease.OutQuad, 0.08f),
                    new Step(EnemyPoses.Recovery(), rec * 0.45f, Ease.InOutQuad),
                    new Step(EnemyPoses.Idle(), rec * 0.45f, Ease.OutQuad));
            }
            else
            {
                PlaySequence(
                    new Step(EnemyPoses.Strike(attackType), 0.02f, Ease.Linear, 0.14f),
                    new Step(EnemyPoses.Recovery(), rec * 0.4f, Ease.InOutQuad),
                    new Step(EnemyPoses.Idle(), rec * 0.4f, Ease.OutQuad));
            }
        }

        /// <summary>The attack was parried: the fist is knocked away and the enemy reels back.</summary>
        public void ResolveParried(float recovery)
        {
            attackDriving = false;
            Animator.ReleaseDrive();
            Animator.SetTremble(0f);
            Rig.ClearGlows();
            CharacterBuilder.SetTrails(Rig, false);
            Rig.Flash(new Color(1f, 0.9f, 0.6f), 0.8f);
            float side = attackType.IsLeftFist() ? 1f : -1f;
            Animator.Jitter(0.13f, 0.07f);
            Animator.Knockback(new Vector2(0.25f * side, 0.5f));
            float rec = Mathf.Max(0.25f, recovery);
            PlaySequence(
                new Step(EnemyPoses.Hurt(side), 0.05f, Ease.OutQuad, 0.18f),
                new Step(EnemyPoses.Recovery(), rec * 0.5f, Ease.InOutQuad),
                new Step(EnemyPoses.Idle(), rec * 0.45f, Ease.OutQuad));
        }

        public void CancelAttack()
        {
            attackDriving = false;
            Animator.ReleaseDrive();
            Animator.SetTremble(0f);
            Rig.ClearGlows();
            CharacterBuilder.SetTrails(Rig, false);
        }

        // ---------------- Reactions ----------------

        public void PlayHurt(float knockback, bool heavy)
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            Rig.Flash(Color.white, heavy ? 1f : 0.8f);
            Animator.Jitter(heavy ? 0.16f : 0.08f, heavy ? 0.12f : 0.06f);
            Animator.Squash(heavy ? 0.16f : 0.08f);
            Animator.Knockback(new Vector2(0.15f * side, 0.6f) * knockback);
            if (Stagger.IsBroken)
            {
                PlaySequence(new Step(EnemyPoses.Hurt(side), 0.05f, Ease.OutQuad, heavy ? 0.12f : 0.06f),
                    new Step(EnemyPoses.Broken(), 0.25f, Ease.OutQuad));
            }
            else
            {
                PlaySequence(new Step(EnemyPoses.Hurt(side), 0.05f, Ease.OutQuad, heavy ? 0.16f : 0.08f),
                    new Step(EnemyPoses.Idle(), 0.35f, Ease.OutQuad));
            }
        }

        public void PlayBroken()
        {
            Rig.Flash(new Color(1f, 0.7f, 0.2f), 1f);
            PlaySequence(new Step(EnemyPoses.Broken(), 0.3f, Ease.OutBack));
        }

        public void RecoverFromBreak()
        {
            Stagger.ClearBreak();
            PlaySequence(new Step(EnemyPoses.Idle(), 0.4f, Ease.OutBack));
        }

        public void PlayDeath()
        {
            CancelAttack();
            Animator.breathe = false;
            Rig.Flash(Color.white, 1f);
            PlaySequence(new Step(EnemyPoses.Broken(), 0.25f, Ease.OutQuad, 0.25f),
                new Step(EnemyPoses.Dead(), 0.6f, Ease.InQuad));
            StartCoroutine(FadeOut(1.4f, 0.8f));
        }

        private System.Collections.IEnumerator FadeOut(float delay, float duration)
        {
            yield return Wait(delay);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                Rig.SetAlpha(1f - Mathf.Clamp01(t / duration));
                yield return null;
            }
        }
    }
}
