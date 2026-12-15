#nullable enable
using DTPlayer.Core.View;
using UnityEngine;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 궤도 카메라 (LEGOBuilder 에서 이식): 중심(target) 을 둘러 yaw · pitch · 거리로 위치를 정함. 모델은 그대로, 카메라만 움직임.
    /// 입력은 목표값(goal)만 바꾸고, 실제 값은 매 프레임 부드럽게 따라감 (프리셋 전환 · 줌이 매끄럽게).
    /// 각도 규약은 Core.View.ViewMath 와 같음.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        const float Smooth = 12f;            // 클수록 빨리 따라감
        const float OrbitDegPerPixel = 0.3f;

        Camera cam = null!;
        Bounds modelBounds;
        Vector3 target, goalTarget;
        float yaw, pitch, distance, goalYaw, goalPitch, goalDistance;
        float minDistance = 1f, maxDistance = 200f;

        public bool Orthographic => cam.orthographic;

        /// <summary>턴테이블 (M5): 초당 이만큼 모델 둘레를 돎 (0 = 멈춤). 끌어서 돌려도 계속 돎</summary>
        public float TurntableSpeed { get; set; }

        void Awake() => cam = GetComponent<Camera>();

        /// <summary>모델에 맞춰 시작: 등각 시점 + 전체 보기, 바로 그 자리로</summary>
        public void Init(Bounds bounds)
        {
            SetBounds(bounds);
            SetPreset(ViewPreset.Iso);
            Fit();
            SnapToGoal();
        }

        /// <summary>모델 경계만 바꿈 (탭 전환: 거리 한계 · 전체 보기 기준)</summary>
        public void SetBounds(Bounds bounds)
        {
            modelBounds = bounds;
            var radius = bounds.extents.magnitude;
            minDistance = Mathf.Max(0.05f, radius * 0.02f);
            maxDistance = Mathf.Max(20f, radius * 8f);
        }

        /// <summary>HTML 트윈의 시점 (카메라 위치 → 바라보는 점, Unity 좌표). 부드럽게 옮겨 감</summary>
        public void LookAt(Vector3 position, Vector3 target)
        {
            var (y, p, d) = ViewMath.FromLookAt(new[] { position.x, position.y, position.z }, new[] { target.x, target.y, target.z });
            goalTarget = target;
            goalYaw = yaw + ViewMath.DeltaYaw(yaw, y);
            goalPitch = p;
            goalDistance = Mathf.Clamp(d, minDistance, maxDistance);
        }

        public void SetPreset(ViewPreset preset)
        {
            var (y, p) = ViewMath.Angles(preset);
            goalYaw = yaw + ViewMath.DeltaYaw(yaw, y); // 짧은 쪽으로 돌기
            goalPitch = p;
        }

        /// <summary>전체 보기: 모델 경계 구가 화면에 다 들어오게 중심 · 거리 조정</summary>
        public void Fit()
        {
            goalTarget = modelBounds.center;
            var radius = modelBounds.extents.magnitude;
            goalDistance = Mathf.Clamp(ViewMath.FitDistance(radius, cam.fieldOfView, cam.aspect), minDistance, maxDistance);
        }

        public void ToggleProjection() => cam.orthographic = !cam.orthographic;

        /// <summary>화면에서 끈 만큼 돌리기 (픽셀)</summary>
        public void Orbit(Vector2 pixels)
        {
            var scale = OrbitDegPerPixel * DpiScale();
            goalYaw += pixels.x * scale;
            goalPitch = ViewMath.ClampPitch(goalPitch - pixels.y * scale);
        }

        /// <summary>화면에서 끈 만큼 중심 이동 (픽셀): 끈 점이 손가락을 따라가게</summary>
        public void Pan(Vector2 pixels)
        {
            var worldPerPixel = 2f * VisibleHalfHeight(goalDistance) / Mathf.Max(1, Screen.height);
            var rot = Quaternion.Euler(goalPitch, goalYaw, 0f);
            goalTarget -= (rot * Vector3.right * pixels.x + rot * Vector3.up * pixels.y) * worldPerPixel;
        }

        /// <summary>확대 · 축소 (factor &lt; 1 = 가까이). 커서 쪽으로 다가감</summary>
        public void Zoom(float factor, Vector2 screenPos)
        {
            var newDistance = Mathf.Clamp(goalDistance * factor, minDistance, maxDistance);
            var applied = newDistance / goalDistance;
            if (TryPointOnFocusPlane(screenPos, out var point)) goalTarget += (point - goalTarget) * (1f - applied);
            goalDistance = newDistance;
        }

        /// <summary>부드러운 전환 없이 바로 목표 위치로 (시작 · 스크린샷용)</summary>
        public void SnapToGoal()
        {
            (target, yaw, pitch, distance) = (goalTarget, goalYaw, goalPitch, goalDistance);
            Apply();
        }

        public bool IsSettled =>
            Vector3.Distance(target, goalTarget) < 0.001f && Mathf.Abs(yaw - goalYaw) < 0.01f &&
            Mathf.Abs(pitch - goalPitch) < 0.01f && Mathf.Abs(distance - goalDistance) < 0.001f;

        void LateUpdate()
        {
            if (TurntableSpeed != 0f) goalYaw += TurntableSpeed * Time.unscaledDeltaTime;
            var t = 1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime);
            target = Vector3.Lerp(target, goalTarget, t);
            yaw = Mathf.Lerp(yaw, goalYaw, t);
            pitch = Mathf.Lerp(pitch, goalPitch, t);
            distance = Mathf.Lerp(distance, goalDistance, t);
            if (IsSettledApprox()) SnapToGoal(); else Apply();
        }

        bool IsSettledApprox() =>
            Vector3.Distance(target, goalTarget) < 0.0005f && Mathf.Abs(yaw - goalYaw) < 0.005f &&
            Mathf.Abs(pitch - goalPitch) < 0.005f && Mathf.Abs(distance - goalDistance) < 0.0005f;

        void Apply()
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target + rot * new Vector3(0f, 0f, -distance), rot);
            cam.orthographicSize = VisibleHalfHeight(distance);
            var radius = modelBounds.extents.magnitude;
            cam.nearClipPlane = Mathf.Max(0.01f, distance * 0.01f);
            cam.farClipPlane = distance + radius * 4f + 100f;
        }

        /// <summary>중심 거리에서 화면 세로의 절반이 덮는 길이 (원근 · 직교 모두 같게 → 전환해도 크기 유지)</summary>
        float VisibleHalfHeight(float d) => ViewMath.OrthoSizeForDistance(d, cam.fieldOfView);

        bool TryPointOnFocusPlane(Vector2 screenPos, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screenPos);
            var plane = new Plane(-transform.forward, target);
            var ok = plane.Raycast(ray, out var enter);
            point = ok ? ray.GetPoint(enter) : target;
            return ok;
        }

        /// <summary>고해상도 폰에서도 같은 손가락 거리에 같은 각도가 돌도록</summary>
        static float DpiScale() => Screen.dpi > 0 ? Mathf.Clamp(96f / Screen.dpi, 0.25f, 2f) : 1f;
    }
}
