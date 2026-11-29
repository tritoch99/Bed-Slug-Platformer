using UnityEngine;

namespace BedSlug
{
    /// <summary>
    /// Platformer follow camera: look-ahead in the facing direction, loose horizontal / tight vertical
    /// damping, clamped to the level, integer pixel scale, shake from Fx.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public float lookAhead = 2.5f;
        public float verticalOffset = 1.5f;
        public float smoothX = 0.3f;
        public float smoothY = 0.18f;
        public float titlePanSpeed = 0.5f;
        public float referenceHeightPixels = 216f;   // ~13.5 tiles tall at an integer pixel scale

        public Transform Target { get; set; }
        public bool TitlePan { get; set; }

        Camera cam;
        Vector2 vel;
        float lead;
        Vector2 pos;
        int panDir = -1;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
        }

        public void SnapTo(Vector2 p)
        {
            pos = Clamp(p + new Vector2(0, verticalOffset));
            vel = Vector2.zero;
            Apply(Vector2.zero);
        }

        void LateUpdate()
        {
            // integer pixel scale so the 16px art stays crisp
            float scale = Mathf.Max(1f, Mathf.Round(Screen.height / referenceHeightPixels));
            cam.orthographicSize = Screen.height / (PixelCanvas.PPU * scale * 2f);

            float dt = Time.unscaledDeltaTime;
            if (TitlePan)
            {
                pos.x += panDir * titlePanSpeed * dt;
                var lvl = LevelBuilder.I;
                float halfW = cam.orthographicSize * cam.aspect;
                if (lvl != null)
                {
                    if (pos.x < halfW + 0.5f) panDir = 1;
                    if (pos.x > lvl.Width - halfW - 0.5f) panDir = -1;
                }
                pos = Clamp(pos);
            }
            else if (Target != null)
            {
                var cat = Target.GetComponent<CatController>();
                float facing = cat != null ? cat.Facing : 1f;
                lead = Mathf.MoveTowards(lead, facing * lookAhead, dt * 4f);
                Vector2 goal = (Vector2)Target.position + new Vector2(lead, verticalOffset);
                pos.x = Mathf.SmoothDamp(pos.x, goal.x, ref vel.x, smoothX, Mathf.Infinity, dt);
                pos.y = Mathf.SmoothDamp(pos.y, goal.y, ref vel.y, smoothY, Mathf.Infinity, dt);
                pos = Clamp(pos);
            }

            float shake = Fx.I != null ? Fx.I.ShakeAmount : 0f;
            Vector2 offset = shake > 0f ? Random.insideUnitCircle * shake : Vector2.zero;
            Apply(offset);
        }

        void Apply(Vector2 offset)
        {
            Vector2 p = pos + offset;
            // snap to the pixel grid to avoid shimmer
            float unit = 1f / PixelCanvas.PPU;
            p.x = Mathf.Round(p.x / unit) * unit;
            p.y = Mathf.Round(p.y / unit) * unit;
            transform.position = new Vector3(p.x, p.y, -10f);
        }

        Vector2 Clamp(Vector2 p)
        {
            var lvl = LevelBuilder.I;
            if (lvl == null || cam == null) return p;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            float minX = halfW, maxX = lvl.Width - halfW;
            float minY = halfH, maxY = lvl.Height - halfH;
            p.x = minX > maxX ? lvl.Width / 2f : Mathf.Clamp(p.x, minX, maxX);
            p.y = minY > maxY ? lvl.Height / 2f : Mathf.Clamp(p.y, minY, maxY);
            return p;
        }
    }
}
