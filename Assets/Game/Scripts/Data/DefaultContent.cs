using System.Collections.Generic;
using DodgeCounter.Core;
using UnityEngine;

namespace DodgeCounter.Data
{
    /// <summary>
    /// Builds the complete default content set in memory. Used when no GameContent asset is assigned, and by the
    /// editor menu "Tools/Dodge Counter/Create Default Data Assets" to write editable .asset files.
    /// </summary>
    public static class DefaultContent
    {
        public sealed class Library
        {
            public GameContent content;
            public readonly Dictionary<string, AttackData> attacks = new Dictionary<string, AttackData>();
            public readonly List<ComboData> combos = new List<ComboData>();
            public readonly List<ScriptableObject> all = new List<ScriptableObject>();
        }

        public static GameContent Create()
        {
            return Build().content;
        }

        public static Library Build()
        {
            var lib = new Library();

            // ---------------- Attacks ----------------
            // Readability rule taught to the player: "dodge AWAY from the cocked fist, or press TOWARD it to parry;
            // step back from anything big, low or grabbing". Directions come from DefaultDirections(type).
            Attack(lib, "RightPunch", "Right Punch", AttackType.RightPunch, 0.25f, 0.75f, 0.75f, 0.45f, 10, false, 1f, 1,
                "Right fist (screen-left) cocks, weight shifts left. Dodge RIGHT, or press LEFT to parry.");
            Attack(lib, "LeftPunch", "Left Punch", AttackType.LeftPunch, 0.25f, 0.75f, 0.75f, 0.45f, 10, false, 1f, 1,
                "Left fist (screen-right) cocks, body rotates the other way. Dodge LEFT, or press RIGHT to parry.");
            Attack(lib, "JabRight", "Quick Jab", AttackType.QuickJabRight, 0.15f, 0.48f, 0.48f, 0.3f, 6, false, 0.85f, 2,
                "Short right jab (screen-left fist). Dodge RIGHT, or press LEFT to parry.");
            Attack(lib, "JabLeft", "Quick Jab", AttackType.QuickJabLeft, 0.15f, 0.48f, 0.48f, 0.3f, 6, false, 0.85f, 2,
                "Short left jab (screen-right fist). Dodge LEFT, or press RIGHT to parry.");
            Attack(lib, "Overhead", "Heavy Overhead", AttackType.Overhead, 0.3f, 1.0f, 1.0f, 0.7f, 18, true, 1f, 2,
                "Both arms raised, weight rocks forward. BACKSTEP (cannot be parried).");
            Attack(lib, "LowSweep", "Low Sweep", AttackType.LowSweep, 0.2f, 0.7f, 0.7f, 0.5f, 12, false, 1f, 2,
                "Body drops low, leg slides outward. BACKSTEP out of range (cannot be parried).");
            Attack(lib, "Grab", "Grab", AttackType.Grab, 0.25f, 0.85f, 0.85f, 0.6f, 15, true, 1f, 3,
                "Both arms spread wide and the enemy leans in. BACKSTEP (cannot be parried).");
            Attack(lib, "Feint", "Feint", AttackType.Feint, 0.25f, 0.65f, 0.9f, 0.25f, 6, false, 1f, 3,
                "Leans BACK (not forward) and shimmies the shoulder. Do NOT press anything - wait.");
            Attack(lib, "DelayedPunch", "Delayed Punch", AttackType.DelayedPunch, 0.2f, 0.6f, 1.3f, 0.45f, 12, false, 1f, 3,
                "Left fist (screen-right) cocks and HOLDS, trembling, then fires. Dodge LEFT on the release, or parry RIGHT.");
            Attack(lib, "HeavyPunch", "Heavy Punch", AttackType.HeavyPunch, 0.3f, 0.95f, 0.95f, 0.6f, 16, true, 1f, 2,
                "Huge right wind-up (screen-left) with a red glow. Dodge RIGHT, or parry LEFT if you dare.");
            Attack(lib, "SwitchRight", "Switch Punch", AttackType.SwitchRight, 0.25f, 0.95f, 0.95f, 0.5f, 12, false, 1f, 4,
                "Shows the left fist (screen-right), then swaps to the right. Only the glowing fist is real: dodge RIGHT, or parry LEFT.");
            Attack(lib, "SwitchLeft", "Switch Punch", AttackType.SwitchLeft, 0.25f, 0.95f, 0.95f, 0.5f, 12, false, 1f, 4,
                "Shows the right fist (screen-left), then swaps to the left. Only the glowing fist is real: dodge LEFT, or parry RIGHT.");
            Attack(lib, "LeapSlam", "Leap Slam", AttackType.LeapSlam, 0.25f, 0.9f, 1.05f, 0.75f, 20, true, 1f, 3,
                "Jumps high with both fists raised, hangs, then crashes down. BACKSTEP on the drop (cannot be parried).");
            Attack(lib, "HeldOverhead", "Bell Ringer", AttackType.HeldOverhead, 0.25f, 0.7f, 1.35f, 0.65f, 14, true, 1f, 4,
                "Overhead that HOLDS, trembling, before it falls. BACKSTEP on the release. A clean hit dazes: tighter dodge windows.");
            Attack(lib, "VenomJab", "Venom Jab", AttackType.VenomJab, 0.18f, 0.55f, 0.55f, 0.35f, 5, false, 0.9f, 3,
                "Right jab with a green glow (screen-left). Dodge RIGHT, or parry LEFT. A clean hit poisons.");
            Inflict(lib, "HeldOverhead", StatusKind.Daze, 2, 20);
            Inflict(lib, "VenomJab", StatusKind.Poison, 3, 4);

            // ---------------- Combos ----------------
            var basic = Combo(lib, "Basic Fighter", 3f, 1f, 0, "RightPunch", "LeftPunch", "Overhead");
            var oneTwo = Combo(lib, "One-Two", 2f, 1f, 0, "LeftPunch", "RightPunch");
            var brute = Combo(lib, "Brute Force", 1.5f, 0.75f, 0, "RightPunch", "RightPunch", "HeavyPunch");
            var crusher = Combo(lib, "Crusher", 1f, 0.5f, 1, "LeftPunch", "Overhead", "RightPunch", "Overhead");

            var aggressive = Combo(lib, "Aggressive Fighter", 3f, 1f, 0, "JabRight", "JabLeft", "LowSweep", "HeavyPunch");
            var rush = Combo(lib, "Rush", 2f, 1f, 0, "JabLeft", "JabRight", "JabLeft", "LowSweep");
            var sweeper = Combo(lib, "Sweeper", 1.5f, 0.8f, 0, "LowSweep", "JabRight", "HeavyPunch");
            var frenzy = Combo(lib, "Frenzy", 1.2f, 0.5f, 1, "JabRight", "JabLeft", "JabRight", "LowSweep", "HeavyPunch");

            var trick = Combo(lib, "Trickster", 3f, 1f, 0, "Feint", "DelayedPunch", "Grab");
            var mindGame = Combo(lib, "Mind Game", 2f, 1f, 0, "RightPunch", "Feint", "LeftPunch", "Grab");
            var patience = Combo(lib, "Patience", 1.5f, 0.8f, 0, "DelayedPunch", "Feint", "RightPunch");
            var snare = Combo(lib, "Snare", 1.2f, 0.5f, 1, "Feint", "JabLeft", "DelayedPunch", "Grab");

            var bossOpen = Combo(lib, "Warden's Greeting", 3f, 1f, 0, "RightPunch", "LeftPunch", "Feint", "Overhead");
            var bossRush = Combo(lib, "Iron Rush", 2f, 1f, 0, "JabRight", "JabLeft", "JabRight", "LowSweep", "HeavyPunch");
            var bossTrick = Combo(lib, "Grave Deceit", 2f, 0.85f, 0, "Feint", "DelayedPunch", "RightPunch", "Grab", "Overhead");
            var bossFury = Combo(lib, "Final Verdict", 2.5f, 0.5f, 0, "LeftPunch", "RightPunch", "Feint", "DelayedPunch", "LowSweep", "HeavyPunch", "Overhead");

            // Version 2: switch punches, slams, status attacks and phase openers.
            var sucker = Combo(lib, "Sucker Punch", 1.5f, 0.5f, 0, "RightPunch", "SwitchLeft", "HeavyPunch");
            var serpent = Combo(lib, "Serpent Hands", 2f, 0.85f, 0, "VenomJab", "JabLeft", "LowSweep", "VenomJab");
            var ashfall = Combo(lib, "Ashfall", 2f, 0.4f, 0, "JabRight", "JabLeft", "VenomJab", "LeapSlam");
            var doubleCross = Combo(lib, "Double Cross", 2f, 0.8f, 0, "SwitchLeft", "SwitchRight", "Grab");
            var hollowBell = Combo(lib, "Hollow Bell", 1.8f, 0.45f, 0, "HeldOverhead", "Feint", "SwitchRight", "DelayedPunch");
            var graveFury = Combo(lib, "Grave Fury", 2f, 0.6f, 0, "LeapSlam", "JabRight", "JabLeft", "SwitchLeft", "HeavyPunch");
            var tollingBell = Combo(lib, "Tolling Bell", 2f, 0.6f, 0, "RightPunch", "HeldOverhead", "VenomJab", "Feint", "LeapSlam");
            var lastRites = Combo(lib, "Last Rites", 2.5f, 0.25f, 0, "Feint", "LeapSlam", "SwitchRight", "SwitchLeft", "VenomJab", "HeldOverhead", "HeavyPunch");

            // ---------------- Enemies ----------------
            var brawler = Enemy(lib, "Hollow Brawler", EnemyTier.Normal, 110, 70, 1f, 2, 4,
                new Color(0.84f, 0.7f, 0.58f), new Color(0.1f, 0.08f, 0.08f), new Color(0.12f, 0.16f, 0.32f),
                new Color(0.22f, 0.3f, 0.16f), new Color(0.45f, 0.08f, 0.08f), 1f,
                "A deserter who still remembers the drills. Honest, readable punches.");
            brawler.combos.AddRange(new[] { basic, oneTwo, brute, crusher, sucker });
            brawler.extensionPool.AddRange(new[] { A(lib, "RightPunch"), A(lib, "LeftPunch") });

            var raider = Enemy(lib, "Ash Raider", EnemyTier.Elite, 150, 90, 1f, 3, 5,
                new Color(0.7f, 0.55f, 0.45f), new Color(0.55f, 0.15f, 0.1f), new Color(0.25f, 0.22f, 0.2f),
                new Color(0.18f, 0.16f, 0.14f), new Color(0.6f, 0.3f, 0.08f), 1.05f,
                "Fast hands, low kicks. Never stops pushing.");
            raider.combos.AddRange(new[] { aggressive, rush, sweeper, frenzy, serpent, ashfall });
            raider.phases.Add(Phase("BURNING RAGE", 0.4f, 1.06f, 1.1f, ashfall, new Color(1f, 0.45f, 0.1f)));
            raider.extensionPool.AddRange(new[] { A(lib, "JabRight"), A(lib, "JabLeft"), A(lib, "LowSweep") });

            var trickster = Enemy(lib, "Veil Trickster", EnemyTier.Elite, 140, 80, 1f, 3, 5,
                new Color(0.78f, 0.78f, 0.82f), new Color(0.85f, 0.85f, 0.9f), new Color(0.2f, 0.1f, 0.26f),
                new Color(0.12f, 0.1f, 0.16f), new Color(0.35f, 0.15f, 0.45f), 0.95f,
                "Lies with every shoulder. Watch the lean, not the fist.");
            trickster.combos.AddRange(new[] { trick, mindGame, patience, snare, doubleCross, hollowBell });
            trickster.phases.Add(Phase("UNVEILED", 0.45f, 1.04f, 1.05f, hollowBell, new Color(0.75f, 0.35f, 1f)));
            trickster.extensionPool.AddRange(new[] { A(lib, "Feint"), A(lib, "DelayedPunch") });

            var warden = Enemy(lib, "The Gravewarden", EnemyTier.Boss, 260, 140, 1.1f, 4, 7,
                new Color(0.62f, 0.66f, 0.6f), new Color(0.05f, 0.05f, 0.06f), new Color(0.08f, 0.08f, 0.1f),
                new Color(0.1f, 0.12f, 0.1f), new Color(0.5f, 0.05f, 0.1f), 1.2f,
                "Keeper of the forest graves. Knows every trick the others used.");
            warden.combos.AddRange(new[] { bossOpen, bossRush, bossTrick, bossFury, graveFury, tollingBell, lastRites });
            warden.phases.Add(Phase("GRAVE FURY", 0.6f, 1.06f, 1.1f, graveFury, new Color(0.3f, 1f, 0.55f)));
            warden.phases.Add(Phase("LAST RITES", 0.25f, 1.12f, 1.2f, lastRites, new Color(1f, 0.15f, 0.2f)));
            warden.extensionPool.AddRange(new[] { A(lib, "RightPunch"), A(lib, "LeftPunch"), A(lib, "Feint"), A(lib, "LowSweep") });

            // ---------------- Skills ----------------
            var attack = Skill(lib, "Attack", "Reliable sword strike. Builds energy.", 0, 10, 1, 12, 8, 1f,
                new[] { 0.32f }, 0.75f, PlayerAttackStyle.Basic, ImpactTier.Normal);
            var heavy = Skill(lib, "Heavy Strike", "A two-handed blow. High damage, strong impact.", 50, 0, 1, 38, 20, 1f,
                new[] { 0.55f }, 1.15f, PlayerAttackStyle.Heavy, ImpactTier.Heavy);
            var quick = Skill(lib, "Quick Combo", "Four rapid slashes.", 45, 0, 4, 8, 5, 1f,
                new[] { 0.25f, 0.4f, 0.55f, 0.75f }, 1.1f, PlayerAttackStyle.Flurry, ImpactTier.Skill);
            var counter = Skill(lib, "Counter Blow", "Punishes an overextended foe. x2 damage after a Perfect Dodge on the final attack.", 35, 0, 1, 18, 12, 2f,
                new[] { 0.3f }, 0.85f, PlayerAttackStyle.Counter, ImpactTier.Skill);
            var breaker = Skill(lib, "Breaker", "Shield-bash aimed at the stance. Massive stagger.", 45, 0, 1, 24, 70, 1f,
                new[] { 0.45f }, 1.0f, PlayerAttackStyle.Breaker, ImpactTier.Heavy);

            var rend = Skill(lib, "Rending Slash", "Two deep cuts. Bleed: 12 or more damage before each of the next 3 enemy turns.", 45, 0, 2, 10, 5, 1f,
                new[] { 0.35f, 0.62f }, 1.05f, PlayerAttackStyle.Rend, ImpactTier.Skill);
            rend.applies = StatusKind.Bleed; rend.statusTurns = 3; rend.statusPower = 12;
            var cripple = Skill(lib, "Crippling Blow", "Strikes the arms. Weaken: the enemy deals 40% less damage for 2 turns.", 40, 0, 1, 20, 15, 1f,
                new[] { 0.42f }, 0.95f, PlayerAttackStyle.Cripple, ImpactTier.Heavy);
            cripple.applies = StatusKind.Weaken; cripple.statusTurns = 2; cripple.statusPower = 40;

            // ---------------- Items ----------------
            var potion = Item(lib, "Healing Potion", "Restores 35% HP.", ItemKind.Heal, 35, 2, new Color(0.9f, 0.25f, 0.3f));
            var ether = Item(lib, "Energy Potion", "Restores 60 energy.", ItemKind.Energy, 60, 2, new Color(0.3f, 0.6f, 1f));
            var herb = Item(lib, "Cleansing Herb", "Cures Poison and Daze, restores 15% HP.", ItemKind.Cleanse, 15, 2, new Color(0.5f, 0.95f, 0.5f));

            // ---------------- Difficulty + settings ----------------
            var easy = Difficulty(lib, "Easy", 160, 420, 140, 1.3f, 0.9f, 0, 0.7f, 0.9f, 140);
            var normal = Difficulty(lib, "Normal", 120, 300, 100, 1f, 1f, 0, 1f, 1f, 100);
            var hard = Difficulty(lib, "Hard", 80, 210, 70, 0.8f, 1.12f, 1, 1.25f, 1.1f, 85);
            easy.parryWindowMs = 120f;
            normal.parryWindowMs = 90f;
            hard.parryWindowMs = 60f;

            var settings = ScriptableObject.CreateInstance<CombatSettings>();
            settings.name = "CombatSettings";
            lib.all.Add(settings);

            var content = ScriptableObject.CreateInstance<GameContent>();
            content.name = "GameContent";
            content.contentVersion = GameContent.CurrentVersion;
            content.combatSettings = settings;
            content.difficulties.AddRange(new[] { easy, normal, hard });
            content.defaultDifficultyIndex = 1;
            content.encounters.AddRange(new[] { brawler, raider, trickster, warden });
            content.basicAttack = attack;
            content.skills.AddRange(new[] { heavy, quick, counter, breaker, rend, cripple });
            content.items.AddRange(new[] { potion, ether, herb });
            content.allAttacks.AddRange(lib.attacks.Values);
            lib.all.Add(content);
            lib.content = content;
            return lib;
        }

        private static AttackData A(Library lib, string key) { return lib.attacks[key]; }

        /// <summary>
        /// The direction rules. The enemy faces the camera, so its RIGHT fist is on screen-LEFT.
        /// Punches: dodge AWAY from the fist, parry TOWARD it. Big / low / grabbing attacks: backstep, no parry.
        /// Feint: do nothing.
        /// </summary>
        public static void DefaultDirections(AttackType type, out DodgeDirection dodge, out DodgeDirection parry)
        {
            if (type.IsRightFist()) { dodge = DodgeDirection.Right; parry = DodgeDirection.Left; }
            else if (type.IsLeftFist()) { dodge = DodgeDirection.Left; parry = DodgeDirection.Right; }
            else { dodge = type == AttackType.Feint ? DodgeDirection.None : DodgeDirection.Back; parry = DodgeDirection.None; }
        }

        private static void Inflict(Library lib, string key, StatusKind kind, int turns, int power)
        {
            var a = lib.attacks[key];
            a.inflicts = kind;
            a.inflictTurns = turns;
            a.inflictPower = power;
        }

        private static EnemyPhase Phase(string phaseName, float hp, float speed, float damage, ComboData opening, Color aura)
        {
            return new EnemyPhase { phaseName = phaseName, hpThreshold = hp, speedMultiplier = speed, damageMultiplier = damage, openingCombo = opening, auraColor = aura };
        }

        private static void Attack(Library lib, string key, string displayName, AttackType type,
            float leadIn, float telegraph, float impact, float recovery, int damage, bool heavy, float windowScale, int rating, string notes)
        {
            var a = ScriptableObject.CreateInstance<AttackData>();
            a.name = "Attack_" + key;
            a.attackName = displayName;
            a.attackType = type;
            DefaultDirections(type, out a.requiredDodge, out a.parryDirection);
            a.schemaVersion = AttackData.CurrentSchema;
            a.leadIn = leadIn;
            a.telegraphDuration = telegraph;
            a.impactTime = impact;
            a.recoveryDuration = recovery;
            a.damage = damage;
            a.isHeavy = heavy;
            a.windowScale = windowScale;
            a.difficultyRating = rating;
            a.designNotes = notes;
            lib.attacks[key] = a;
            lib.all.Add(a);
        }

        private static ComboData Combo(Library lib, string comboName, float weight, float belowHp, int minDifficulty, params string[] keys)
        {
            var c = ScriptableObject.CreateInstance<ComboData>();
            c.name = "Combo_" + comboName.Replace(" ", "").Replace("'", "");
            c.comboName = comboName;
            c.weight = weight;
            c.availableBelowHp = belowHp;
            c.minDifficultyIndex = minDifficulty;
            foreach (var k in keys) c.attacks.Add(lib.attacks[k]);
            lib.combos.Add(c);
            lib.all.Add(c);
            return c;
        }

        private static EnemyData Enemy(Library lib, string enemyName, EnemyTier tier, int hp, int stagger, float dmgMul, int minLen, int maxLen,
            Color skin, Color hair, Color coat, Color pants, Color cape, float scale, string description)
        {
            var e = ScriptableObject.CreateInstance<EnemyData>();
            e.name = "Enemy_" + enemyName.Replace(" ", "");
            e.enemyName = enemyName;
            e.tier = tier;
            e.maxHp = hp;
            e.maxStagger = stagger;
            e.damageMultiplier = dmgMul;
            e.minComboLength = minLen;
            e.maxComboLength = maxLen;
            e.skinColor = skin;
            e.hairColor = hair;
            e.coatColor = coat;
            e.pantsColor = pants;
            e.capeColor = cape;
            e.bodyScale = scale;
            e.description = description;
            lib.all.Add(e);
            return e;
        }

        private static SkillData Skill(Library lib, string skillName, string desc, int cost, int gain, int hits, int dmg, int stagger,
            float counterMul, float[] hitTimes, float duration, PlayerAttackStyle style, ImpactTier tier)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.name = "Skill_" + skillName.Replace(" ", "");
            s.skillName = skillName;
            s.description = desc;
            s.energyCost = cost;
            s.energyGain = gain;
            s.hits = hits;
            s.damagePerHit = dmg;
            s.staggerPerHit = stagger;
            s.counterChanceMultiplier = counterMul;
            s.hitTimes = hitTimes;
            s.actionDuration = duration;
            s.style = style;
            s.impactTier = tier;
            lib.all.Add(s);
            return s;
        }

        private static ItemData Item(Library lib, string itemName, string desc, ItemKind kind, int amount, int count, Color color)
        {
            var i = ScriptableObject.CreateInstance<ItemData>();
            i.name = "Item_" + itemName.Replace(" ", "");
            i.itemName = itemName;
            i.description = desc;
            i.kind = kind;
            i.amount = amount;
            i.startingCount = count;
            i.color = color;
            lib.all.Add(i);
            return i;
        }

        private static DifficultySettings Difficulty(Library lib, string displayName, float perfectMs, float normalMs, float bufferMs,
            float telegraph, float speed, int comboBonus, float dmgMul, float hpMul, int playerHp)
        {
            var d = ScriptableObject.CreateInstance<DifficultySettings>();
            d.name = "Difficulty_" + displayName;
            d.displayName = displayName;
            d.perfectWindowMs = perfectMs;
            d.normalWindowMs = normalMs;
            d.inputBufferMs = bufferMs;
            d.telegraphMultiplier = telegraph;
            d.attackSpeedMultiplier = speed;
            d.comboLengthBonus = comboBonus;
            d.enemyDamageMultiplier = dmgMul;
            d.enemyHpMultiplier = hpMul;
            d.playerMaxHp = playerHp;
            lib.all.Add(d);
            return d;
        }
    }
}
