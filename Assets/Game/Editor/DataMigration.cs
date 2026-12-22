using System.Collections.Generic;
using DodgeCounter.Data;
using UnityEditor;
using UnityEngine;

namespace DodgeCounter.EditorTools
{
    /// <summary>
    /// Upgrades existing data assets when the data format changes.
    /// Schema 2 (parry): punches now dodge AWAY from the fist and parry TOWARD it; difficulties get parry windows.
    /// Runs automatically after scripts reload (outside Play mode). Only assets below the current schema are touched.
    /// </summary>
    [InitializeOnLoad]
    public static class DataMigration
    {
        static DataMigration()
        {
            EditorApplication.delayCall += RunWhenIdle;
        }

        /// <summary>
        /// Adds default content introduced after an existing GameContent asset was made. Existing assets keep their
        /// values; only missing attacks, combos, phases, skills and items are added, and impact profiles that still
        /// hold the old defaults move to the new ones.
        /// </summary>
        private static void MergeNewContent()
        {
            const string root = "Assets/Game/Data";
            var content = AssetDatabase.LoadAssetAtPath<GameContent>(root + "/GameContent.asset");
            if (content == null || content.contentVersion >= GameContent.CurrentVersion) return;

            var lib = DefaultContent.Build();
            var map = new Dictionary<ScriptableObject, ScriptableObject>();
            T Mapped<T>(T source) where T : ScriptableObject => source != null && map.TryGetValue(source, out var m) ? (T)m : source;

            int created = 0;
            foreach (var so in lib.all) // attacks come before the combos that use them
            {
                string folder = so is AttackData ? "Attacks" : so is ComboData ? "Combos" : so is SkillData ? "Skills" : so is ItemData ? "Items" : null;
                if (folder == null) continue;
                string path = root + "/" + folder + "/" + so.name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (existing != null) { map[so] = existing; continue; }
                if (so is ComboData combo)
                    for (int i = 0; i < combo.attacks.Count; i++) combo.attacks[i] = Mapped(combo.attacks[i]);
                AssetDatabase.CreateAsset(so, path);
                created++;
            }

            foreach (var source in lib.content.encounters)
            {
                var enemy = AssetDatabase.LoadAssetAtPath<EnemyData>(root + "/Enemies/" + source.name + ".asset");
                if (enemy == null) continue;
                foreach (var c in source.combos) AddMissing(enemy.combos, Mapped(c));
                if (enemy.phases.Count == 0)
                    foreach (var p in source.phases) { p.openingCombo = Mapped(p.openingCombo); enemy.phases.Add(p); }
                EditorUtility.SetDirty(enemy);
            }
            foreach (var a in lib.content.allAttacks) AddMissing(content.allAttacks, Mapped(a));
            foreach (var s in lib.content.skills) AddMissing(content.skills, Mapped(s));
            foreach (var i in lib.content.items) AddMissing(content.items, Mapped(i));

            var settings = content.combatSettings;
            if (settings != null)
            {
                var fresh = lib.content.combatSettings;
                if (Mathf.Approximately(settings.normalHit.hitStop, 0.05f)) settings.normalHit = fresh.normalHit;
                if (Mathf.Approximately(settings.heavyHit.hitStop, 0.12f)) settings.heavyHit = fresh.heavyHit;
                if (Mathf.Approximately(settings.skillHit.hitStop, 0.09f)) settings.skillHit = fresh.skillHit;
                if (Mathf.Approximately(settings.parry.hitStop, 0.1f)) settings.parry = fresh.parry;
                EditorUtility.SetDirty(settings);
            }

            content.contentVersion = GameContent.CurrentVersion;
            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
            Debug.Log("[DodgeCounter] Added " + created + " new data assets (content version " + GameContent.CurrentVersion + ").");
        }

        private static void AddMissing<T>(List<T> list, T item) where T : ScriptableObject
        {
            if (item != null && !list.Contains(item)) list.Add(item);
        }

        private static void RunWhenIdle()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged += OnPlayModeChanged;
                return;
            }
            Migrate();
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Migrate();
        }

        [MenuItem("Tools/Dodge Counter/Upgrade Data Assets", priority = 30)]
        public static void Migrate()
        {
            MergeNewContent();
            int upgraded = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AttackData"))
            {
                var attack = AssetDatabase.LoadAssetAtPath<AttackData>(AssetDatabase.GUIDToAssetPath(guid));
                if (attack == null || attack.schemaVersion >= AttackData.CurrentSchema) continue;
                DefaultContent.DefaultDirections(attack.attackType, out attack.requiredDodge, out attack.parryDirection);
                attack.schemaVersion = AttackData.CurrentSchema;
                EditorUtility.SetDirty(attack);
                upgraded++;
            }

            if (upgraded > 0)
            {
                foreach (string guid in AssetDatabase.FindAssets("t:DifficultySettings"))
                {
                    var d = AssetDatabase.LoadAssetAtPath<DifficultySettings>(AssetDatabase.GUIDToAssetPath(guid));
                    if (d == null) continue;
                    if (d.displayName == "Easy") d.parryWindowMs = 120f;
                    else if (d.displayName == "Hard") d.parryWindowMs = 60f;
                    else d.parryWindowMs = 90f;
                    EditorUtility.SetDirty(d);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("[DodgeCounter] Upgraded " + upgraded + " attack assets to schema " + AttackData.CurrentSchema +
                          " (dodge away from the fist, parry toward it).");
            }
        }
    }
}
