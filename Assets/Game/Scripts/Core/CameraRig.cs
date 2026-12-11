using UnityEngine;

namespace ShadowEscape
{
    // Orthographic follow camera: size 5.5, leads in the facing direction, clamped to level bounds.
    public sealed class CameraRig : MonoBehaviour
    {
        public const float Size = 5.5f;
        public Transform Target; public Rect Bounds = new Rect(-1000, -1000, 2000, 2000);
        public float Lead = 1.5f, Smooth = .15f, VerticalOffset = 1.6f;
        Camera cam; Vector2 velocity; float leadNow;

        void Awake() { cam = GetComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = Size; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.03f, .035f, .05f); }

        public void Snap()
        {
            if (Target == null) return;
            var p = Desired(); transform.position = new Vector3(p.x, p.y, -10f);
        }
        Vector2 Desired()
        {
            float halfH = Size, halfW = Size * cam.aspect;
            float x = Target.position.x + leadNow, y = Target.position.y + VerticalOffset;
            float minX = Bounds.xMin + halfW, maxX = Bounds.xMax - halfW, minY = Bounds.yMin + halfH, maxY = Bounds.yMax - halfH;
            x = minX > maxX ? Bounds.center.x : Mathf.Clamp(x, minX, maxX);
            y = minY > maxY ? Bounds.center.y : Mathf.Clamp(y, minY, maxY);
            return new Vector2(x, y);
        }
        void LateUpdate()
        {
            if (Target == null) return;
            var player = PlayerController.Instance;
            float wantLead = player != null ? player.Facing * Lead : 0f;
            leadNow = Mathf.MoveTowards(leadNow, wantLead, 4f * Time.deltaTime);
            var d = Desired(); var cur = (Vector2)transform.position;
            var next = Vector2.SmoothDamp(cur, d, ref velocity, Smooth);
            transform.position = new Vector3(next.x, next.y, -10f);
        }
    }
}
