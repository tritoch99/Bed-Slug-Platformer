using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BedSlug
{
    public static class Ease
    {
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
        public static float Linear(float t) => t;

        public static IEnumerator Tween(float duration, System.Action<float> apply, System.Func<float, float> ease, bool unscaled = true)
        {
            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }
    }

    /// <summary>Pooled sprite particles, screen shake and hit-stop. One per scene.</summary>
    public class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }

        // Tunables (live-editable)
        public float shakeDecay = 4f;
        public float hitStopScale = 0.05f;

        class Bit
        {
            public SpriteRenderer sr;
            public Vector2 vel;
            public float life, maxLife, gravity, spin, size;
            public Color color;
            public bool fade = true;
        }

        readonly List<Bit> live = new();
        readonly Stack<Bit> pool = new();
        float shake;
        float hitStopUntil;

        public float ShakeAmount => shake;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; Time.timeScale = 1f; }

        Bit Get()
        {
            if (pool.Count > 0) { var b = pool.Pop(); b.sr.gameObject.SetActive(true); return b; }
            var go = new GameObject("fx");
            go.transform.SetParent(transform);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 50;
            return new Bit { sr = sr };
        }

        public void Burst(Vector2 pos, int count, Color[] colors, float speed, float gravity = 10f, float life = 0.6f, float size = 1f, Sprite sprite = null)
        {
            for (int i = 0; i < count; i++)
            {
                var b = Get();
                b.sr.sprite = sprite ? sprite : Art.Pixel;
                float a = Random.value * Mathf.PI * 2f;
                b.vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.8f + 0.5f) * speed * Random.Range(0.4f, 1f);
                b.gravity = gravity;
                b.maxLife = b.life = life * Random.Range(0.7f, 1.2f);
                b.color = colors[Random.Range(0, colors.Length)];
                b.spin = Random.Range(-720f, 720f);
                b.size = size * Random.Range(0.7f, 1.3f);
                b.fade = true;
                b.sr.transform.position = pos;
                b.sr.transform.localScale = Vector3.one * b.size;
                b.sr.color = b.color;
                live.Add(b);
            }
        }

        public void Float(Vector2 pos, Sprite sprite, Color color, Vector2 vel, float life, float size = 1f)
        {
            var b = Get();
            b.sr.sprite = sprite;
            b.vel = vel; b.gravity = 0; b.spin = 0;
            b.maxLife = b.life = life;
            b.color = color; b.size = size;
            b.sr.transform.position = pos;
            b.sr.transform.rotation = Quaternion.identity;
            b.sr.transform.localScale = Vector3.one * size;
            b.sr.color = color;
            live.Add(b);
        }

        public void Shake(float amount) { shake = Mathf.Max(shake, amount); }

        public void HitStop(float seconds)
        {
            hitStopUntil = Time.unscaledTime + seconds;
            if (Time.timeScale > 0f) Time.timeScale = hitStopScale;
        }

        void Update()
        {
            if (hitStopUntil > 0f && Time.unscaledTime >= hitStopUntil)
            {
                hitStopUntil = 0f;
                if (GameManager.I == null || !GameManager.I.IsPaused) Time.timeScale = 1f;
            }

            shake = Mathf.MoveTowards(shake, 0f, shakeDecay * Time.unscaledDeltaTime * Mathf.Max(0.2f, shake));
            float dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var b = live[i];
                b.life -= dt;
                if (b.life <= 0f)
                {
                    b.sr.gameObject.SetActive(false);
                    pool.Push(b);
                    live.RemoveAt(i);
                    continue;
                }
                b.vel.y -= b.gravity * dt;
                var tr = b.sr.transform;
                tr.position += (Vector3)(b.vel * dt);
                tr.Rotate(0, 0, b.spin * dt);
                if (b.fade)
                {
                    var c = b.color;
                    c.a *= Mathf.Clamp01(b.life / b.maxLife * 2f);
                    b.sr.color = c;
                }
            }
        }
    }
}
