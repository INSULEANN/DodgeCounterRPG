using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Base for character animation controllers: plays pose sequences on a PuppetAnimator using scaled time
    /// (so hit-stop freezes them and slow motion slows them, matching the combat clock).
    /// A sprite/Animator-based implementation can replace this later without touching combat logic:
    /// combat only calls the public Play* methods and passes explicit timestamps.
    /// </summary>
    public abstract class AnimationController : MonoBehaviour
    {
        public PuppetRig Rig { get; protected set; }
        public PuppetAnimator Animator { get; protected set; }

        private Coroutine sequence;

        protected void InitRig(PuppetRig rig)
        {
            Rig = rig;
            Animator = rig.gameObject.AddComponent<PuppetAnimator>();
            Animator.Init(rig);
        }

        public struct Step
        {
            public PuppetPose pose;
            public float duration;
            public Ease ease;
            public float hold;
            public System.Action onArrive;

            public Step(PuppetPose pose, float duration, Ease ease = Ease.OutQuad, float hold = 0f, System.Action onArrive = null)
            {
                this.pose = pose; this.duration = duration; this.ease = ease; this.hold = hold; this.onArrive = onArrive;
            }
        }

        public void PlaySequence(params Step[] steps)
        {
            StopSequence();
            sequence = StartCoroutine(RunSteps(steps));
        }

        public void StopSequence()
        {
            if (sequence != null) StopCoroutine(sequence);
            sequence = null;
        }

        private IEnumerator RunSteps(IList<Step> steps)
        {
            foreach (var s in steps)
            {
                Animator.TweenTo(s.pose, s.duration, s.ease);
                yield return Wait(s.duration);
                s.onArrive?.Invoke();
                if (s.hold > 0f) yield return Wait(s.hold);
            }
            sequence = null;
        }

        /// <summary>Waits in scaled (combat) time.</summary>
        public static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                yield return null;
                t += Time.deltaTime;
            }
        }
    }
}
