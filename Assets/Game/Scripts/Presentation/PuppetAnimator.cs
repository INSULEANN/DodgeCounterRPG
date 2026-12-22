using UnityEngine;

namespace DodgeCounter.Presentation
{
    public enum Ease { Linear, OutQuad, InQuad, InOutQuad, OutCubic, InCubic, OutBack, OutElastic }

    public static class Easing
    {
        public static float Apply(Ease e, float t)
        {
            t = Mathf.Clamp01(t);
            switch (e)
            {
                case Ease.OutQuad: return 1f - (1f - t) * (1f - t);
                case Ease.InQuad: return t * t;
                case Ease.InOutQuad: return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
                case Ease.OutCubic: return 1f - Mathf.Pow(1f - t, 3f);
                case Ease.InCubic: return t * t * t;
                case Ease.OutBack:
                    const float c1 = 1.70158f, c3 = c1 + 1f;
                    return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
                case Ease.OutElastic:
                    if (t <= 0f || t >= 1f) return t;
                    return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
                default: return t;
            }
        }
    }

    /// <summary>
    /// Drives a PuppetRig. Two ways to animate:
    ///  - TweenTo(pose, duration, ease): fire-and-forget transitions (dodges, hit reactions, recovery).
    ///  - Drive(pose): the caller computes the pose every frame from an explicit timeline (enemy attacks are
    ///    sampled from combat time so animation can never drift from the gameplay impact timestamp).
    /// Additive layers on top: idle breathing, knockback spring, tremble.
    /// </summary>
    public class PuppetAnimator : MonoBehaviour
    {
        public PuppetRig Rig { get; private set; }

        private PuppetPose current = new PuppetPose();
        private PuppetPose from = new PuppetPose();
        private PuppetPose to = new PuppetPose();
        private readonly PuppetPose composed = new PuppetPose();
        private float tweenTime, tweenDuration;
        private Ease tweenEase;
        private bool tweening;
        private bool driven;

        [Tooltip("Idle breathing amplitude (world units).")]
        public float breatheAmplitude = 0.04f;
        public float breatheSpeed = 2.2f;
        public bool breathe = true;

        private Vector2 knockOffset, knockVelocity;
        private float tremble;
        private float jitterTime, jitterAmount;
        private float squash;

        public PuppetPose CurrentPose => current;
        public bool IsTweening => tweening;

        public void Init(PuppetRig rig)
        {
            Rig = rig;
        }

        public void SetPose(PuppetPose pose)
        {
            current = pose.Clone();
            tweening = false;
            driven = false;
        }

        public void TweenTo(PuppetPose target, float duration, Ease ease = Ease.OutQuad)
        {
            driven = false;
            if (duration <= 0.0001f) { SetPose(target); return; }
            from = current.Clone();
            to = target.Clone();
            tweenTime = 0f;
            tweenDuration = duration;
            tweenEase = ease;
            tweening = true;
        }

        /// <summary>Externally sampled pose for this frame.</summary>
        public void Drive(PuppetPose pose)
        {
            driven = true;
            tweening = false;
            System.Array.Copy(pose.parts, current.parts, PuppetPose.Count);
        }

        public void ReleaseDrive() => driven = false;

        /// <summary>Push the whole body (world-space direction), springs back automatically.</summary>
        public void Knockback(Vector2 impulse)
        {
            knockVelocity += impulse * 14f;
        }

        /// <summary>Violent shake in REAL time, so a struck body vibrates while hit-stop freezes everything else.</summary>
        public void Jitter(float realSeconds, float amount)
        {
            jitterTime = realSeconds;
            jitterAmount = amount;
        }

        /// <summary>Flattens the body for a moment (0.2 = 20%), then springs back.</summary>
        public void Squash(float amount) => squash = Mathf.Max(squash, amount);

        public void SetTremble(float amount) => tremble = amount;

        private void LateUpdate()
        {
            if (Rig == null) return;
            float dt = Time.deltaTime;

            if (tweening && !driven)
            {
                tweenTime += dt;
                float t = Easing.Apply(tweenEase, tweenTime / tweenDuration);
                PuppetPose.Lerp(from, to, t, current);
                if (tweenTime >= tweenDuration) tweening = false;
            }

            // Critically-damped-ish spring for knockback.
            const float stiffness = 140f, damping = 18f;
            Vector2 accel = -stiffness * knockOffset - damping * knockVelocity;
            knockVelocity += accel * dt;
            knockOffset += knockVelocity * dt;

            System.Array.Copy(current.parts, composed.parts, PuppetPose.Count);
            var root = composed.parts[(int)Part.Root];
            root.pos += knockOffset;
            if (tremble > 0f)
                root.pos += new Vector2(Mathf.Sin(Time.time * 71f), Mathf.Sin(Time.time * 53f)) * (0.03f * tremble);
            if (jitterTime > 0f)
            {
                jitterTime -= Time.unscaledDeltaTime;
                root.pos.x += (Time.frameCount % 2 == 0 ? 1f : -1f) * jitterAmount;
            }
            if (squash > 0.001f)
            {
                root.scale = new Vector2(root.scale.x * (1f + squash), root.scale.y * (1f - squash));
                squash = Mathf.MoveTowards(squash, 0f, dt * 1.6f);
            }
            composed.parts[(int)Part.Root] = root;

            if (breathe)
            {
                var body = composed.parts[(int)Part.Body];
                float b = Mathf.Sin(Time.time * breatheSpeed);
                body.pos.y += b * breatheAmplitude;
                body.scale.y *= 1f + b * 0.012f;
                composed.parts[(int)Part.Body] = body;
            }

            Rig.ApplyPose(composed);
        }
    }
}
