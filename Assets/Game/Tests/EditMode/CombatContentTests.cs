using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.Data;
using NUnit.Framework;

namespace DodgeCounter.Tests
{
    /// <summary>Statuses, switch-punch fairness, enemy phases and player loadouts.</summary>
    public class CombatContentTests
    {
        [Test]
        public void Status_RefreshesInsteadOfStacking_AndExpires()
        {
            var set = new StatusSet();
            set.Apply(StatusKind.Poison, 3, 4);
            set.Apply(StatusKind.Poison, 2, 6);
            Assert.AreEqual(1, set.Count);
            Assert.AreEqual(3, set.TurnsLeft(StatusKind.Poison));
            Assert.AreEqual(6, set.TickDamage(StatusKind.Poison));
            for (int i = 0; i < 3; i++) set.EndTurn();
            Assert.IsFalse(set.Has(StatusKind.Poison));
        }

        [Test]
        public void SwitchPunch_RevealsTheRealFist_BeforeAnyPressCounts()
        {
            var content = DefaultContent.Create();
            foreach (var enemy in content.encounters)
            foreach (var diff in content.difficulties)
            foreach (var a in content.allAttacks)
            {
                if (!a.attackType.IsSwitch()) continue;
                float speed = enemy.phases.Count > 0 ? enemy.phases[enemy.phases.Count - 1].speedMultiplier : 1f;
                var spec = a.ToSpec(diff, 1f, speed);
                var w = diff.ToWindows().Scaled(spec.WindowScale);
                double revealed = spec.Telegraph * AttackTypeInfo.SwitchPoint;
                Assert.Greater(spec.Impact - w.NormalEarly - w.Buffer, revealed, a.name + " on " + diff.displayName + " vs " + enemy.enemyName);
            }
        }

        [Test]
        public void EnragedPhases_KeepWindupsReadable()
        {
            var content = DefaultContent.Create();
            foreach (var enemy in content.encounters)
            foreach (var phase in enemy.phases)
            foreach (var diff in content.difficulties)
            foreach (var a in content.allAttacks)
                Assert.Greater(a.ToSpec(diff, 1f, phase.speedMultiplier).Telegraph, 0.3, a.name + " in " + phase.phaseName);
        }

        [Test]
        public void EnemyPhases_AreOrdered_AndOpenersFitTheComboLimits()
        {
            var content = DefaultContent.Create();
            foreach (var enemy in content.encounters)
            {
                float last = 1f;
                foreach (var p in enemy.phases)
                {
                    Assert.Less(p.hpThreshold, last, enemy.enemyName);
                    last = p.hpThreshold;
                    Assert.IsNotNull(p.openingCombo, enemy.enemyName + " " + p.phaseName);
                    Assert.That(p.openingCombo.attacks.Count, Is.InRange(enemy.minComboLength, enemy.maxComboLength), p.phaseName);
                    var opener = new EnemyAI(1).ChooseCombo(enemy, p.hpThreshold, 1, 0, p.openingCombo);
                    CollectionAssert.AreEqual(p.openingCombo.attacks, opener);
                }
            }
            var boss = content.encounters[content.encounters.Count - 1];
            Assert.AreEqual(0, boss.PhaseCountAt(1f));
            Assert.AreEqual(1, boss.PhaseCountAt(0.5f));
            Assert.AreEqual(2, boss.PhaseCountAt(0.1f), "One huge hit can skip straight to the last phase");
        }

        [Test]
        public void Weaken_And_PhaseDamage_ScaleAttackDamage()
        {
            var content = DefaultContent.Create();
            var boss = content.encounters[3];
            var attacks = new[] { content.allAttacks[0] };
            var diff = content.difficulties[1];
            int normal = EnemyAttackController.BuildSpecs(attacks, diff, boss)[0].Damage;
            Assert.Less(EnemyAttackController.BuildSpecs(attacks, diff, boss, null, 0.65f)[0].Damage, normal);
            Assert.Greater(EnemyAttackController.BuildSpecs(attacks, diff, boss, boss.phases[1])[0].Damage, normal);
        }

        [Test]
        public void Music_LayersAreAudible_SameLength_AndLoopWithoutAClick()
        {
            var go = new UnityEngine.GameObject("music");
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                go.AddComponent<Presentation.MusicManager>().Init();
                UnityEngine.Debug.Log("[DodgeCounter] Music synthesis: " + watch.ElapsedMilliseconds + " ms");
                int length = -1;
                foreach (var source in go.GetComponents<UnityEngine.AudioSource>())
                {
                    var data = new float[source.clip.samples];
                    source.clip.GetData(data, 0);
                    if (length < 0) length = data.Length;
                    Assert.AreEqual(length, data.Length, source.clip.name);
                    double sum = 0;
                    float peak = 0f;
                    foreach (float v in data)
                    {
                        Assert.IsFalse(float.IsNaN(v), source.clip.name);
                        sum += v * v;
                        peak = UnityEngine.Mathf.Max(peak, UnityEngine.Mathf.Abs(v));
                    }
                    UnityEngine.Debug.Log("[DodgeCounter] " + source.clip.name + " rms " + System.Math.Sqrt(sum / data.Length).ToString("0.000") + " peak " + peak.ToString("0.00"));
                    Assert.Greater(System.Math.Sqrt(sum / data.Length), 0.015, source.clip.name + " is too quiet");
                    Assert.Less(peak, 0.99f, source.clip.name + " clips");
                    Assert.Less(UnityEngine.Mathf.Abs(data[0] - data[data.Length - 1]), 0.15f, source.clip.name + " clicks at the loop");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void CleansingHerb_ClearsAilments_EvenAtFullHealth()
        {
            var content = DefaultContent.Create();
            var herb = content.items.Find(i => i.kind == ItemKind.Cleanse);
            var bag = new InventorySystem(content.items);
            var hp = new HealthSystem(100);
            var energy = new ResourcePool(100, 0);
            var statuses = new StatusSet();
            Assert.IsFalse(bag.CanUse(herb, hp, energy, statuses), "Nothing to cure");
            statuses.Apply(StatusKind.Daze, 2, 20);
            Assert.IsTrue(bag.CanUse(herb, hp, energy, statuses));
            bag.Use(herb, hp, energy, statuses);
            Assert.AreEqual(0, statuses.Count);
        }
    }
}
