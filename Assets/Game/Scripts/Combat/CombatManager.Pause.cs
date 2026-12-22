using DodgeCounter.Core;
using DodgeCounter.Presentation;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>Pausing. Everything in a fight runs on scaled time or checks Paused, so nothing moves meanwhile.</summary>
    public partial class CombatManager
    {
        private const float CountSeconds = 0.7f;
        private float resumeIn;

        public bool Paused { get; private set; }
        public bool Resuming => Paused && resumeIn > 0f;
        private bool CanPause => Phase != CombatPhase.None && !ui.ResultScreenOpen;

        /// <summary>Stops the fight. Pressed during the countdown, it opens the menu again.</summary>
        public void Pause()
        {
            if (!CanPause || (Paused && !Resuming)) return;
            Paused = true;
            resumeIn = 0f;
            fx.Paused = true;
            music.Paused = true;
            sfx.Play(Sfx.UiMove);
            if (Phase == CombatPhase.Training) ui.ShowPause("Skip Training", "You can open it again with How to Fight.");
            else ui.ShowPause("Leave Fight", "Leaving ends this fight. Rewards you already earned are kept.");
        }

        /// <summary>Counts down first when an attack is on its way; otherwise goes on at once.</summary>
        public void Resume()
        {
            if (!Paused || Resuming) return;
            sfx.Play(Sfx.UiConfirm);
            if (!Runner.IsRunning) { Unpause(); return; }
            resumeIn = 3 * CountSeconds;
            ui.ShowPauseCount(3);
        }

        public void LeaveFight()
        {
            if (!Paused || Resuming) return;
            sfx.Play(Sfx.UiMove);
            if (Phase == CombatPhase.Training) ShowTitle();
            else LeaveRun();
        }

        private void TickPause()
        {
            if (!Resuming) return;
            resumeIn -= Mathf.Min(Time.unscaledDeltaTime, 0.1f); // the first frame after a phone call is very long
            if (resumeIn <= 0f) Unpause();
            else ui.ShowPauseCount(Mathf.CeilToInt(resumeIn / CountSeconds));
        }

        private void Unpause()
        {
            resumeIn = 0f;
            if (!Paused) return;
            Paused = false;
            fx.Paused = false;
            music.Paused = false;
            ui.HidePause();
        }

        private void OnBack()
        {
            if (Paused) Resume();
            else if (ui.HandleBack()) sfx.Play(Sfx.UiMove);
            else Pause();
        }

        /// <summary>A phone call or another app.</summary>
        private void OnApplicationPause(bool away)
        {
            if (away && ui != null) Pause();
        }

        /// <summary>On a phone also the notification shade. A PC window may lose focus without stopping the fight.</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && ui != null && Application.isMobilePlatform) Pause();
        }
    }
}
