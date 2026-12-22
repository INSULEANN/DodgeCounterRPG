using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Keeps a 9-unit-wide portrait view on any screen.
    ///  - Taller than 9:16 (modern phones): widens nothing, extends the view upward; the bottom edge stays at
    ///    y = -8 so characters keep the same distance from the bottom controls.
    ///  - Wider than 9:16 (PC window, editor Game view): pillarboxes to 9:16 so the portrait layout is preserved.
    /// The UI canvas is Screen Space - Camera on this camera, so it follows the same viewport.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFitter : MonoBehaviour
    {
        public const float TargetAspect = 9f / 16f;
        public const float WorldWidth = 9f;
        public const float BottomY = -8f;

        private Camera cam;
        private int lastW, lastH;

        public void Awake()
        {
            cam = GetComponent<Camera>();
            Apply();
        }

        private void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH) Apply();
        }

        public void Apply()
        {
            if (cam == null) cam = GetComponent<Camera>();
            lastW = Screen.width;
            lastH = Screen.height;
            float screenAspect = (float)Screen.width / Mathf.Max(1, Screen.height);

            if (screenAspect > TargetAspect)
            {
                float w = TargetAspect / screenAspect;
                cam.rect = new Rect((1f - w) / 2f, 0f, w, 1f);
                cam.orthographicSize = WorldWidth / 2f / TargetAspect; // 8
            }
            else
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                cam.orthographicSize = WorldWidth / 2f / screenAspect;
            }

            var p = transform.position;
            transform.position = new Vector3(p.x, BottomY + cam.orthographicSize, p.z);
        }
    }
}
