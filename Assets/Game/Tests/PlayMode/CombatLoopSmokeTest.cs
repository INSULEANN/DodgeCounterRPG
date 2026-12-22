using System.Collections;
using System.IO;
using DodgeCounter.Bootstrap;
using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.Data;
using DodgeCounter.InputHandling;
using DodgeCounter.Meta;
using DodgeCounter.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DodgeCounter.Tests
{
    /// <summary>
    /// Boots the real game, plays one full enemy combo with an automatic "perfect" player, counterattacks,
    /// and checks the loop returns to the enemy turn. Any logged error/exception fails the test.
    /// Screenshots go to the folder in env var DC_SCREENSHOT_DIR (skipped when unset).
    /// </summary>
    public class CombatLoopSmokeTest
    {
        private string shotDir;

        [UnityTest]
        public IEnumerator FullCombatLoop_PerfectPlayer_CounterattacksAndReturnsToEnemyTurn()
        {
            shotDir = System.Environment.GetEnvironmentVariable("DC_SCREENSHOT_DIR");
            PlayerPrefs.DeleteAll();

            yield return null;
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null) boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            float t0 = Time.realtimeSinceStartup;
            while (boot.Combat == null && Time.realtimeSinceStartup - t0 < 5f) yield return null;
            var combat = boot.Combat;
            Assert.IsNotNull(combat, "CombatManager was not created");
            Assert.AreEqual(CombatPhase.None, combat.Phase, "Game should start on the title screen");
            yield return WaitFrames(5);
            Shot("01_title");

            combat.Difficulty.Apply(1);
            combat.StartRun();
            Assert.AreEqual(CombatPhase.Intro, combat.Phase);
            yield return WaitForPhase(combat, CombatPhase.EnemyCombo, 8f);

            var runner = combat.Runner;
            int dodgeable = 0;
            bool telegraphShot = false;
            bool parryShot = false;
            int lastIndex = -1;
            t0 = Time.realtimeSinceStartup;
            while (combat.Phase == CombatPhase.EnemyCombo && Time.realtimeSinceStartup - t0 < 40f)
            {
                if (runner.IsRunning && runner.CurrentStage == ComboRunner.Stage.Active)
                {
                    if (runner.Index != lastIndex)
                    {
                        lastIndex = runner.Index;
                        if (runner.Current.Required != DodgeDirection.None) dodgeable++;
                    }
                    double sinceStart = runner.Time - runner.AttackStartTime;
                    if (!telegraphShot && sinceStart > runner.Current.Telegraph * 0.8)
                    {
                        telegraphShot = true;
                        Shot("02_telegraph_" + runner.Current.Name.Replace(" ", ""));
                    }
                    // Parry every punch (toward the fist), dodge everything else.
                    if (!runner.HasCommitted && runner.Current.Required != DodgeDirection.None && runner.Time >= runner.ImpactTime - 0.02)
                    {
                        bool parry = runner.Current.Parry != DodgeDirection.None;
                        runner.SubmitDodge(parry ? runner.Current.Parry : runner.Current.Required);
                        if (parry && !parryShot) { parryShot = true; yield return null; yield return null; Shot("02b_parry"); }
                    }
                }
                yield return null;
            }

            Assert.AreNotEqual(CombatPhase.Defeat, combat.Phase, "Perfect player should never be defeated");
            Assert.AreEqual(0, combat.Stats.failures, "Auto-dodger at impact time should never fail");
            Assert.AreEqual(dodgeable, combat.Stats.perfects + combat.Stats.parries, "Every real attack should be a Perfect Dodge or a Parry");
            Assert.Greater(combat.Stats.parries, 0, "The first combo of every enemy contains a punch, which should be parried");
            Assert.AreEqual(combat.Player.Health.Max, combat.Player.Health.Current, "No damage taken");
            Assert.IsTrue(combat.Bonus.Flawless, "Parries and perfect dodges make a flawless combo");

            yield return WaitForPhase(combat, CombatPhase.PlayerCommand, 5f);
            yield return WaitFrames(5);
            Shot("03_command_menu");

            int enemyHpBefore = combat.Enemy.Health.Current;
            combat.ChooseSkill(combat.Content.basicAttack);
            Assert.AreEqual(CombatPhase.PlayerAction, combat.Phase);

            bool actionShot = false;
            t0 = Time.realtimeSinceStartup;
            while (combat.Phase == CombatPhase.PlayerAction && Time.realtimeSinceStartup - t0 < 10f)
            {
                if (!actionShot && combat.Enemy.Health.Current < enemyHpBefore) { actionShot = true; Shot("04_counter_hit"); }
                yield return null;
            }

            Assert.Less(combat.Enemy.Health.Current, enemyHpBefore, "Counterattack must damage the enemy");
            Assert.That(combat.Phase == CombatPhase.EnemyTurnStart || combat.Phase == CombatPhase.EnemyCombo || combat.Phase == CombatPhase.PlayerCommand,
                "After the counterattack the loop must continue, got " + combat.Phase);

            // Second turn: let the enemy hit us (no input) to exercise the failure path and its effects.
            yield return WaitForPhase(combat, CombatPhase.EnemyCombo, 5f);
            t0 = Time.realtimeSinceStartup;
            bool hitShot = false;
            while (combat.Phase == CombatPhase.EnemyCombo && Time.realtimeSinceStartup - t0 < 40f)
            {
                if (!hitShot && combat.Stats.failures > 0) { hitShot = true; yield return WaitFrames(3); Shot("05_player_hit"); }
                yield return null;
            }
            Assert.Greater(combat.Stats.failures, 0, "Undodged attacks must count as failures");
            Assert.Less(combat.Player.Health.Current, combat.Player.Health.Max, "Undodged attacks must deal damage");
        }

        /// <summary>
        /// Boss fight through the new systems: phase changes with their signature combos, statuses both ways, the
        /// six-skill menu, a knock-out, and the RPG layer receiving the victory.
        /// </summary>
        [UnityTest]
        public IEnumerator BossFight_PhasesStatusesAndRewards()
        {
            shotDir = System.Environment.GetEnvironmentVariable("DC_SCREENSHOT_DIR");
            PlayerPrefs.DeleteAll();
            foreach (var old in Object.FindObjectsByType<GameBootstrap>(FindObjectsInactive.Include)) Object.Destroy(old.gameObject);
            yield return null;

            var content = DefaultContent.Create();
            var boss = content.encounters[3];
            content.encounters.Clear();
            content.encounters.Add(boss);
            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.content = content;
            yield return WaitFrames(3);
            var combat = boot.Combat;

            string save = Path.Combine(Application.temporaryCachePath, "dc_test_profile.json");
            File.Delete(save);
            File.Delete(save + ".bak");
            var walker = new SimulatedActivitySource { stepsPerMinute = 6000 };
            var meta = boot.gameObject.AddComponent<MetaGameController>();
            meta.Init(combat, new ProfileStore(save), walker);
            Assert.IsTrue(meta.Progress.CreateCharacter("Tester", "knight"));
            CollectionAssert.AreEqual(new[] { "Heavy Strike" }, meta.Progress.Profile.equippedSkills);
            combat.SetLoadout(new PlayerLoadout { bonusHp = 20 }); // every skill, for the menu check

            combat.Difficulty.Apply(1);
            combat.StartRun();
            Assert.AreEqual(content.difficulties[1].playerMaxHp + 20, combat.Player.Health.Max, "Loadout HP");
            Assert.IsTrue(combat.Music.IsPlaying);

            // One look at each new wind-up, taking the hits (god mode off so statuses land).
            foreach (var type in new[] { AttackType.SwitchLeft, AttackType.LeapSlam, AttackType.HeldOverhead, AttackType.VenomJab })
            {
                combat.TestAttack = content.allAttacks.Find(a => a.attackType == type);
                yield return WaitForPhase(combat, CombatPhase.EnemyCombo, 12f);
                yield return ShootWindup(combat, type);
                yield return FinishCombo(combat, false);
                yield return WaitForPhase(combat, CombatPhase.PlayerCommand, 5f);
                if (type == AttackType.HeldOverhead) Assert.IsTrue(combat.Player.Statuses.Has(StatusKind.Daze), "Bell Ringer dazes");
                if (type == AttackType.VenomJab) Assert.IsTrue(combat.Player.Statuses.Has(StatusKind.Poison), "Venom Jab poisons");
                combat.Player.Health.Heal(999);
                if (type != AttackType.VenomJab) combat.ChooseSkill(content.basicAttack);
            }
            combat.TestAttack = null;
            combat.Player.Energy.Add(999);
            Object.FindAnyObjectByType<PlayerInputHandler>().enabled = false;
            combat.GodMode = true;

            // Bleed + weaken land on the enemy and tick.
            combat.ChooseSkill(content.skills.Find(s => s.applies == StatusKind.Bleed));
            yield return WaitForPhase(combat, CombatPhase.EnemyCombo, 8f);
            Assert.AreEqual(2, combat.Enemy.Statuses.TurnsLeft(StatusKind.Bleed), "Bleed ticked once before the enemy turn");
            Shot("06_status");
            yield return FinishCombo(combat, true);

            // Force each phase through the real path: drop HP just above the threshold, then attack.
            for (int phase = 1; phase <= boss.phases.Count; phase++)
            {
                yield return WaitForPhase(combat, CombatPhase.PlayerCommand, 8f);
                if (phase == 1)
                {
                    combat.Player.Energy.Add(999);
                    Object.FindAnyObjectByType<CombatUIManager>().HandleNumber(3);
                    yield return WaitFrames(3);
                    Shot("07_skill_menu");
                }
                int wanted = Mathf.FloorToInt(boss.phases[phase - 1].hpThreshold * combat.Enemy.Health.Max) + 1;
                combat.Enemy.Health.TakeDamage(combat.Enemy.Health.Current - wanted);
                Assert.AreEqual(phase - 1, combat.Enemy.PhaseIndex);
                combat.ChooseSkill(content.basicAttack);
                float t = Time.realtimeSinceStartup;
                while (combat.Enemy.PhaseIndex < phase && Time.realtimeSinceStartup - t < 6f) yield return null;
                Assert.AreEqual(phase, combat.Enemy.PhaseIndex, "Phase should start after the attack");
                yield return WaitFrames(50);
                Shot("08_phase" + (phase + 1));
                yield return WaitForPhase(combat, CombatPhase.EnemyCombo, 8f);
                Assert.AreEqual(boss.phases[phase - 1].openingCombo.attacks.Count, combat.Runner.AttackCount, "Signature combo opens the phase");
                yield return FinishCombo(combat, true);
            }

            yield return WaitForPhase(combat, CombatPhase.PlayerCommand, 8f);
            combat.Enemy.Health.TakeDamage(combat.Enemy.Health.Current - 1);
            combat.Player.Energy.Add(999);
            combat.ChooseSkill(content.skills.Find(s => s.skillName == "Heavy Strike"));
            float t1 = Time.realtimeSinceStartup;
            while (!combat.Enemy.Health.IsDead && Time.realtimeSinceStartup - t1 < 5f) yield return null;
            yield return WaitFrames(4);
            Shot("09_ko");
            yield return WaitForPhase(combat, CombatPhase.Victory, 8f);

            var profile = meta.Progress.Profile;
            Assert.Contains("The Gravewarden", profile.defeatedBosses);
            Assert.Contains("graves_quiet", profile.unlockedBeats);
            Assert.Greater(profile.coins, 0);
            Assert.Greater(meta.Progress.Activity.Day(meta.Progress.Today).steps, 0, "Simulated walking reached the profile");
            meta.Save();
            Assert.AreEqual(profile.playerId, new ProfileStore(save).Load().playerId);
            Object.Destroy(boot.gameObject);
        }

        private IEnumerator ShootWindup(CombatManager combat, AttackType type)
        {
            var runner = combat.Runner;
            int failuresBefore = combat.Stats.failures;
            while (runner.CurrentStage != ComboRunner.Stage.Active) yield return null;
            if (type.IsSwitch())
            {
                while (runner.Time - runner.AttackStartTime < runner.Current.Telegraph * 0.38) yield return null;
                Shot("10_" + type + "_fake");
            }
            while (runner.Time < runner.ImpactTime - 0.14) yield return null;
            Shot("10_" + type + "_windup");
            while (combat.Stats.failures == failuresBefore && combat.Phase == CombatPhase.EnemyCombo) yield return null;
            yield return null;
            yield return null;
            if (type == AttackType.LeapSlam) Shot("10_" + type + "_hit");
        }

        /// <summary>Plays out the current combo, dodging perfectly or standing still.</summary>
        private static IEnumerator FinishCombo(CombatManager combat, bool dodge)
        {
            var runner = combat.Runner;
            float t0 = Time.realtimeSinceStartup;
            while (combat.Phase == CombatPhase.EnemyCombo && Time.realtimeSinceStartup - t0 < 40f)
            {
                if (!dodge && combat.Player.Health.Fraction < 0.6f) combat.Player.Health.Heal(50);
                if (dodge && runner.CurrentStage == ComboRunner.Stage.Active && !runner.HasCommitted &&
                    runner.Current.Required != DodgeDirection.None && runner.Time >= runner.ImpactTime - 0.02)
                    runner.SubmitDodge(runner.Current.Required);
                yield return null;
            }
        }

        private static IEnumerator WaitForPhase(CombatManager combat, CombatPhase phase, float timeout)
        {
            float t0 = Time.realtimeSinceStartup;
            while (combat.Phase != phase && Time.realtimeSinceStartup - t0 < timeout) yield return null;
            Assert.AreEqual(phase, combat.Phase, "Timed out waiting for " + phase);
        }

        private static IEnumerator WaitFrames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>Renders the main camera (world + Screen Space - Camera UI) at 540x960 into a PNG.</summary>
        private void Shot(string name)
        {
            if (string.IsNullOrEmpty(shotDir)) return;
            var cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(540, 960, 24);
            var oldRect = cam.rect;
            var oldTarget = cam.targetTexture;
            cam.targetTexture = rt;
            cam.rect = new Rect(0, 0, 1, 1);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(540, 960, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 540, 960), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = oldTarget;
            cam.rect = oldRect;
            Directory.CreateDirectory(shotDir);
            File.WriteAllBytes(Path.Combine(shotDir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
        }
    }
}
