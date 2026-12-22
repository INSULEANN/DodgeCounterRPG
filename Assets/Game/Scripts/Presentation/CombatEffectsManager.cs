using System.Collections.Generic;
using DodgeCounter.Data;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// All "game feel": hit-stop, slow motion, trauma-based camera shake, screen flash, impact particles,
    /// shockwave rings, slash arcs, afterimages and floating damage numbers. Strengths come from ImpactProfiles
    /// in CombatSettings so every category (normal, heavy, skill, perfect dodge, enemy critical) is tunable.
    /// </summary>
    public class CombatEffectsManager : MonoBehaviour
    {
        private CombatSettings settings;
        private Camera cam;
        private Transform shakeTarget;
        private Image flashImage;

        private float trauma;
        private float hitStopRemaining;
        private float slowMoRemaining;
        private float slowMoScale = 1f;
        private float flashAlpha;
        private Color flashColor = Color.white;
        private float seed;
        private float zoom;
        private Vector2 zoomFocus;
        private Vector2 kick;

        private readonly List<Particle> particles = new List<Particle>();
        private readonly Stack<SpriteRenderer> spritePool = new Stack<SpriteRenderer>();
        private readonly List<FloatText> texts = new List<FloatText>();
        private readonly List<Ghost> ghosts = new List<Ghost>();
        private Font font;

        public bool IsHitStopped => hitStopRemaining > 0f;
        public float ShakeMultiplierOverride = 1f;

        private class Particle
        {
            public SpriteRenderer sr;
            public Vector2 velocity;
            public float life, maxLife, gravity, drag, startScale, endScale, spin;
            public float stretch = 1f; // width multiplier: > 1 makes a streak
            public Color color;
        }

        private class FloatText
        {
            public TextMesh mesh;
            public float life, maxLife, scale;
            public Vector3 velocity;
            public Color color;
        }

        private class Ghost
        {
            public List<SpriteRenderer> parts;
            public float life, maxLife;
            public Color color;
        }

        public void Init(CombatSettings combatSettings, Camera camera, Transform shakeTransform, Image flash)
        {
            settings = combatSettings;
            cam = camera;
            shakeTarget = shakeTransform;
            flashImage = flash;
            seed = Random.value * 100f;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ---------------- Time ----------------

        public void HitStop(float realSeconds)
        {
            hitStopRemaining = Mathf.Max(hitStopRemaining, realSeconds);
        }

        public void SlowMotion(float scale, float realSeconds)
        {
            slowMoScale = scale;
            slowMoRemaining = Mathf.Max(slowMoRemaining, realSeconds);
        }

        /// <summary>Freezes the fight. This class owns Time.timeScale, so the pause goes through here.</summary>
        public bool Paused
        {
            get => paused;
            set { paused = value; Time.timeScale = value ? 0f : 1f; }
        }
        private bool paused;

        public void ResetTime()
        {
            hitStopRemaining = 0f;
            slowMoRemaining = 0f;
            Time.timeScale = 1f;
        }

        // ---------------- Camera / screen ----------------

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        public void Flash(Color color, float alpha)
        {
            if (alpha <= flashAlpha && color == flashColor) return;
            flashColor = color;
            flashAlpha = Mathf.Max(flashAlpha, alpha);
        }

        /// <summary>Snaps the view toward a point, then eases back. strength 1 = a full heavy hit.</summary>
        public void ZoomPunch(Vector3 worldFocus, float strength)
        {
            if (shakeTarget == null) return;
            zoom = Mathf.Max(zoom, strength);
            zoomFocus = shakeTarget.InverseTransformPoint(worldFocus);
        }

        /// <summary>Shoves the view along the hit direction.</summary>
        public void Kick(Vector2 direction, float strength)
        {
            kick += direction.normalized * (settings.directionalKick * strength);
        }

        // ---------------- Composite impacts ----------------

        /// <summary>Impact with a direction: adds sparks, a camera shove and a punch-in scaled by the profile.</summary>
        public void DirectionalImpact(ImpactProfile p, Vector3 position, Vector2 direction, Color particleColor)
        {
            Impact(p, position, particleColor);
            float power = Mathf.Clamp01(p.shakeTrauma / 0.65f);
            Streaks(position, direction, 4 + Mathf.RoundToInt(power * 10f), particleColor, 9f + power * 8f);
            Kick(direction, power);
            ZoomPunch(position, power);
            if (power > 0.8f) SpeedLines(position, Color.white, 18);
        }

        /// <summary>Fists hitting the ground: low, wide dust plus a flat ring.</summary>
        public void GroundSlam(Vector3 position, float strength)
        {
            AddTrauma(0.35f * strength);
            Kick(Vector2.down, strength);
            for (int i = 0; i < 16; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f;
                var sr = Rent(ProceduralSprites.SoftCircle, 505);
                sr.transform.position = position + new Vector3(side * Random.Range(0.1f, 0.6f), Random.Range(-0.1f, 0.15f));
                sr.transform.rotation = Quaternion.identity;
                particles.Add(new Particle
                {
                    sr = sr, velocity = new Vector2(side * Random.Range(2f, 7f), Random.Range(0.2f, 1.8f)) * strength, life = 0,
                    maxLife = Random.Range(0.35f, 0.7f), drag = 4f, startScale = Random.Range(0.4f, 0.8f), endScale = 1.6f,
                    color = new Color(0.62f, 0.65f, 0.7f, 0.45f)
                });
            }
            ApplyNewParticles();
        }

        /// <summary>Full impact: freeze, shake, flash, particles, shockwave ring.</summary>
        public void Impact(ImpactProfile p, Vector3 position, Color particleColor)
        {
            HitStop(p.hitStop);
            AddTrauma(p.shakeTrauma);
            if (p.flashAlpha > 0f) Flash(p.flashColor, p.flashAlpha);
            Burst(position, p.particles, particleColor, 5f + p.particles * 0.2f);
            Ring(position, particleColor, 0.4f, 1.6f + p.shakeTrauma * 2f, 0.25f);
        }

        public void PerfectDodge(Vector3 position, PuppetRig rig)
        {
            var p = settings.perfectDodge;
            HitStop(p.hitStop);
            SlowMotion(settings.perfectSlowMoScale, settings.perfectSlowMoDuration);
            AddTrauma(p.shakeTrauma);
            Flash(p.flashColor, p.flashAlpha);
            Burst(position, p.particles, new Color(0.6f, 0.95f, 1f), 6f);
            Ring(position, new Color(0.6f, 0.95f, 1f), 0.5f, 3.2f, 0.4f);
            Afterimage(rig, new Color(0.45f, 0.9f, 1f, 0.6f), 0.45f);
        }

        // ---------------- Particles ----------------

        public void Burst(Vector3 position, int count, Color color, float speed, float gravity = -14f)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float s = speed * Random.Range(0.35f, 1f);
                var sr = Rent(ProceduralSprites.Square, 520);
                sr.transform.position = position + (Vector3)(Random.insideUnitCircle * 0.2f);
                sr.transform.rotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
                var c = Color.Lerp(color, Color.white, Random.Range(0f, 0.5f));
                particles.Add(new Particle
                {
                    sr = sr, velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.8f + 0.3f) * s,
                    life = 0, maxLife = Random.Range(0.25f, 0.55f), gravity = gravity, drag = 3f,
                    startScale = Random.Range(0.08f, 0.18f), endScale = 0f, spin = Random.Range(-720f, 720f), color = c
                });
            }
            ApplyNewParticles();
        }

        /// <summary>Fast sparks in a cone around the direction, drawn as streaks.</summary>
        public void Streaks(Vector3 position, Vector2 direction, int count, Color color, float speed)
        {
            float baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + Random.Range(-38f, 38f);
                float rad = angle * Mathf.Deg2Rad;
                var sr = Rent(ProceduralSprites.Square, 522);
                sr.transform.position = position;
                sr.transform.rotation = Quaternion.Euler(0, 0, angle);
                particles.Add(new Particle
                {
                    sr = sr, velocity = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * speed * Random.Range(0.5f, 1.1f), life = 0,
                    maxLife = Random.Range(0.14f, 0.3f), drag = 5f, startScale = Random.Range(0.05f, 0.09f), endScale = 0.01f,
                    stretch = Random.Range(7f, 13f), color = Color.Lerp(color, Color.white, Random.Range(0.2f, 0.8f))
                });
            }
            ApplyNewParticles();
        }

        /// <summary>Manga-style lines pointing at the focus, for the biggest hits only.</summary>
        public void SpeedLines(Vector3 focus, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.Range(-0.3f, 0.3f)) * 360f / count;
                float rad = angle * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                var sr = Rent(ProceduralSprites.Square, 512);
                sr.transform.position = focus + (Vector3)(dir * Random.Range(4.2f, 5.8f));
                sr.transform.rotation = Quaternion.Euler(0, 0, angle);
                particles.Add(new Particle
                {
                    sr = sr, velocity = dir * 5f, life = 0, maxLife = Random.Range(0.12f, 0.2f), startScale = Random.Range(0.05f, 0.1f),
                    endScale = 0.01f, stretch = Random.Range(28f, 50f), color = new Color(color.r, color.g, color.b, 0.55f)
                });
            }
            ApplyNewParticles();
        }

        /// <summary>Sizes/colours freshly spawned particles immediately so they never render a frame at pool defaults.</summary>
        private void ApplyNewParticles() => UpdateParticles(0f);

        public void Ring(Vector3 position, Color color, float startScale, float endScale, float duration)
        {
            var sr = Rent(ProceduralSprites.Ring, 515);
            sr.transform.position = position;
            sr.transform.rotation = Quaternion.identity;
            particles.Add(new Particle
            {
                sr = sr, life = 0, maxLife = duration, startScale = startScale, endScale = endScale, color = color, drag = 0, gravity = 0
            });
            ApplyNewParticles();
        }

        public void SlashArc(Vector3 position, float rotation, float size, Color color)
        {
            var sr = Rent(ProceduralSprites.Slash, 516);
            sr.transform.position = position;
            sr.transform.rotation = Quaternion.Euler(0, 0, rotation);
            particles.Add(new Particle
            {
                sr = sr, life = 0, maxLife = 0.18f, startScale = size, endScale = size * 1.25f, color = color, drag = 0, gravity = 0
            });
            ApplyNewParticles();
        }

        public void Sparkle(Vector3 position, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var sr = Rent(ProceduralSprites.SoftCircle, 518);
                sr.transform.position = position + new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(-0.6f, 0.4f));
                particles.Add(new Particle
                {
                    sr = sr, velocity = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(1.5f, 3f)), life = 0,
                    maxLife = Random.Range(0.5f, 0.9f), gravity = 0, drag = 1f, startScale = 0.35f, endScale = 0f, color = color
                });
            }
            ApplyNewParticles();
        }

        // ---------------- Damage numbers ----------------

        public void DamageNumber(Vector3 position, string text, Color color, float scale = 1f)
        {
            var go = new GameObject("DamageNumber");
            go.transform.SetParent(transform, false);
            go.transform.position = position + new Vector3(Random.Range(-0.3f, 0.3f), 0, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = 72;
            tm.characterSize = 0.06f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 600;

            // Dark outline copy behind
            var shadow = new GameObject("Shadow").AddComponent<TextMesh>();
            shadow.transform.SetParent(go.transform, false);
            shadow.transform.localPosition = new Vector3(0.05f, -0.05f, 0);
            shadow.font = font; shadow.text = text; shadow.fontSize = 72; shadow.characterSize = 0.06f;
            shadow.anchor = TextAnchor.MiddleCenter; shadow.alignment = TextAlignment.Center; shadow.fontStyle = FontStyle.Bold;
            shadow.color = new Color(0, 0, 0, 0.8f);
            var smr = shadow.GetComponent<MeshRenderer>();
            smr.sharedMaterial = font.material;
            smr.sortingOrder = 599;

            texts.Add(new FloatText { mesh = tm, life = 0, maxLife = 0.9f, scale = scale, velocity = new Vector3(0, 2.2f, 0), color = color });
        }

        // ---------------- Afterimages ----------------

        public void Afterimage(PuppetRig rig, Color color, float duration)
        {
            var parts = new List<SpriteRenderer>();
            var root = new GameObject("Afterimage").transform;
            root.SetParent(transform, false);
            foreach (var src in rig.Renderers)
            {
                if (src == null || !src.enabled || src.color.a < 0.6f) continue;
                var sr = new GameObject("g").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(root, false);
                sr.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
                sr.transform.localScale = src.transform.lossyScale;
                sr.sprite = src.sprite;
                sr.color = color;
                sr.sortingOrder = src.sortingOrder - 150;
                parts.Add(sr);
            }
            ghosts.Add(new Ghost { parts = parts, life = 0, maxLife = duration, color = color });
        }

        // ---------------- Update ----------------

        private void Update()
        {
            if (paused) return;
            float udt = Time.unscaledDeltaTime;

            // Time scale: hit-stop (0) beats slow motion beats normal.
            if (hitStopRemaining > 0f) hitStopRemaining -= udt;
            else if (slowMoRemaining > 0f) slowMoRemaining -= udt;
            float target = hitStopRemaining > 0f ? 0f : slowMoRemaining > 0f ? slowMoScale : 1f;
            Time.timeScale = target;

            UpdateParticles(Time.deltaTime);
            UpdateTexts(Time.deltaTime);
            UpdateGhosts(udt);

            if (flashImage != null)
            {
                flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, udt * 3.5f);
                var c = flashColor;
                c.a = flashAlpha;
                flashImage.color = c;
                flashImage.enabled = flashAlpha > 0.001f;
            }
        }

        private void LateUpdate()
        {
            if (shakeTarget == null || paused) return;
            float udt = Time.unscaledDeltaTime;
            trauma = Mathf.MoveTowards(trauma, 0f, settings.traumaDecayPerSecond * udt);
            float mul = settings.shakeMultiplier * ShakeMultiplierOverride;
            float shake = trauma * trauma * mul;
            float t = Time.unscaledTime * 25f;
            float ox = (Mathf.PerlinNoise(seed, t) * 2f - 1f) * settings.maxShakeOffset * shake;
            float oy = (Mathf.PerlinNoise(seed + 1f, t) * 2f - 1f) * settings.maxShakeOffset * shake;
            float rot = (Mathf.PerlinNoise(seed + 2f, t) * 2f - 1f) * settings.maxShakeRotation * shake;
            // The pull back is slower than the snap in, and runs through hit-stop so the freeze still breathes.
            zoom = Mathf.Lerp(zoom, 0f, 1f - Mathf.Exp(-7f * udt));
            kick = Vector2.Lerp(kick, Vector2.zero, 1f - Mathf.Exp(-12f * udt));
            float scale = 1f + zoom * settings.zoomPunch * mul;
            Vector2 offset = zoomFocus * (1f - scale) + Vector2.ClampMagnitude(kick * mul, settings.maxShakeOffset * 1.2f);
            shakeTarget.localScale = new Vector3(scale, scale, 1f);
            shakeTarget.localPosition = new Vector3(ox + offset.x, oy + offset.y, 0);
            shakeTarget.localRotation = Quaternion.Euler(0, 0, rot);
        }

        private void UpdateParticles(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.life += dt;
                float k = p.life / p.maxLife;
                if (k >= 1f)
                {
                    Return(p.sr);
                    particles.RemoveAt(i);
                    continue;
                }
                p.velocity += Vector2.up * p.gravity * dt;
                p.velocity *= 1f / (1f + p.drag * dt);
                p.sr.transform.position += (Vector3)(p.velocity * dt);
                p.sr.transform.Rotate(0, 0, p.spin * dt);
                float s = Mathf.Lerp(p.startScale, p.endScale, k);
                p.sr.transform.localScale = new Vector3(s * p.stretch, s, 1);
                var c = p.color;
                c.a *= 1f - k * k;
                p.sr.color = c;
            }
        }

        private void UpdateTexts(float dt)
        {
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var t = texts[i];
                t.life += dt;
                float k = t.life / t.maxLife;
                if (k >= 1f || t.mesh == null)
                {
                    if (t.mesh != null) Destroy(t.mesh.gameObject);
                    texts.RemoveAt(i);
                    continue;
                }
                t.mesh.transform.position += t.velocity * dt;
                t.velocity *= 1f / (1f + 4f * dt);
                float pop = k < 0.12f ? Mathf.Lerp(1.8f, 1f, k / 0.12f) : 1f;
                float s = t.scale * pop;
                t.mesh.transform.localScale = new Vector3(s, s, 1);
                var c = t.color;
                c.a = k > 0.6f ? 1f - (k - 0.6f) / 0.4f : 1f;
                t.mesh.color = c;
                if (t.mesh.transform.childCount > 0)
                {
                    var shadow = t.mesh.transform.GetChild(0).GetComponent<TextMesh>();
                    if (shadow != null) shadow.color = new Color(0f, 0f, 0f, 0.8f * c.a);
                }
            }
        }

        private void UpdateGhosts(float dt)
        {
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i];
                g.life += dt;
                float k = g.life / g.maxLife;
                if (k >= 1f)
                {
                    if (g.parts.Count > 0 && g.parts[0] != null) Destroy(g.parts[0].transform.parent.gameObject);
                    ghosts.RemoveAt(i);
                    continue;
                }
                var c = g.color;
                c.a *= 1f - k;
                foreach (var sr in g.parts) if (sr != null) sr.color = c;
            }
        }

        private SpriteRenderer Rent(Sprite sprite, int order)
        {
            SpriteRenderer sr;
            if (spritePool.Count > 0) sr = spritePool.Pop();
            else
            {
                sr = new GameObject("fx").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(transform, false);
            }
            sr.gameObject.SetActive(true);
            sr.transform.localScale = Vector3.zero; // sized by ApplyNewParticles() before it can render
            sr.color = Color.clear;
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void Return(SpriteRenderer sr)
        {
            sr.gameObject.SetActive(false);
            spritePool.Push(sr);
        }

        public void ClearAll()
        {
            foreach (var p in particles) Return(p.sr);
            particles.Clear();
            foreach (var t in texts) if (t.mesh != null) Destroy(t.mesh.gameObject);
            texts.Clear();
            trauma = 0f;
            zoom = 0f;
            kick = Vector2.zero;
            flashAlpha = 0f;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}
