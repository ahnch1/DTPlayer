#nullable enable
using System;
using DTPlayer.Core.View;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace DTPlayer.App.View
{
    /// <summary>
    /// 마우스 · 터치 · 키보드 → 카메라 + 클릭 (LEGOBuilder 에서 이식, 상자 선택은 뺌)
    ///   마우스: 왼쪽 끌기 = 회전, 오른쪽 · 가운데 끌기 = 이동, 휠 = 확대 (커서 쪽)
    ///   터치:   한 손가락 = 회전, 두 손가락 = 이동 + 벌리기/오므리기 확대
    ///   키:     1~7 = 시점(등각 · 정면 · 후면 · 좌 · 우 · 상 · 하), F = 전체 보기, P = 원근/직교
    /// 조금만 움직이고 뗀 것은 끌기가 아니라 클릭(탭) → Clicked (부품 정보에 씀). 화면 버튼 위에서 시작한 누름은 카메라 · 클릭에 주지 않음.
    /// </summary>
    public sealed class ViewerInput : MonoBehaviour
    {
        /// <summary>클릭 · 탭 (화면 좌표, 아래가 0)</summary>
        public event Action<Vector2>? Clicked;

        CameraRig rig = null!;
        Func<Vector2, bool> isOverUi = _ => false;
        bool pressAllowed, dragging, tapCandidate;
        Vector2 pressPos;
        float lastPinch;
        Vector2 lastCentroid;
        int lastTouchCount;

        public void Init(CameraRig rig, Func<Vector2, bool> isOverUi)
        {
            this.rig = rig;
            this.isOverUi = isOverUi;
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void Update()
        {
            if (rig == null) return;
            if (Touch.activeTouches.Count > 0 || lastTouchCount > 0) HandleTouch();
            else HandleMouse();
            HandleKeys();
        }

        /// <summary>이만큼(픽셀) 넘게 움직여야 끌기. 고해상도 화면은 더 크게</summary>
        static float DragThreshold => 6f * (Screen.dpi > 0 ? Mathf.Max(1f, Screen.dpi / 96f) : 1f);

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            var overUi = isOverUi(pos);

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
            {
                pressAllowed = !overUi;
                dragging = false;
                pressPos = pos;
            }
            var anyHeld = mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed;
            if (anyHeld && pressAllowed && !dragging && (pos - pressPos).magnitude > DragThreshold) dragging = true;

            var delta = mouse.delta.ReadValue();
            if (pressAllowed && dragging && delta != Vector2.zero)
            {
                if (mouse.leftButton.isPressed) rig.Orbit(delta);
                else if (mouse.rightButton.isPressed || mouse.middleButton.isPressed) rig.Pan(delta);
            }
            if (pressAllowed && !dragging && mouse.leftButton.wasReleasedThisFrame) Clicked?.Invoke(pos);

            var scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f && !overUi)
            {
                // Windows 는 한 칸에 120, 다른 곳은 1 인 경우가 있어 맞춤
                var notches = Mathf.Abs(scroll) >= 30f ? scroll / 120f : scroll;
                rig.Zoom(Mathf.Pow(0.88f, notches), pos);
            }
        }

        void HandleTouch()
        {
            var touches = Touch.activeTouches;
            var count = touches.Count;
            if (count != lastTouchCount)
            {
                if (lastTouchCount == 0)
                {
                    pressPos = touches[0].screenPosition;
                    pressAllowed = !isOverUi(pressPos);
                    dragging = false;
                    tapCandidate = pressAllowed;
                }
                else if (count == 0)
                {
                    if (tapCandidate && !dragging) Clicked?.Invoke(pressPos);
                    tapCandidate = false;
                }
                if (count >= 2)
                {
                    tapCandidate = false;
                    lastCentroid = (touches[0].screenPosition + touches[1].screenPosition) * 0.5f;
                    lastPinch = Vector2.Distance(touches[0].screenPosition, touches[1].screenPosition);
                }
                lastTouchCount = count;
                return;
            }
            if (!pressAllowed || count == 0) return;

            if (count == 1)
            {
                var p = touches[0].screenPosition;
                if (!dragging && (p - pressPos).magnitude > DragThreshold) dragging = true;
                if (dragging) rig.Orbit(touches[0].delta);
                return;
            }
            var centroid = (touches[0].screenPosition + touches[1].screenPosition) * 0.5f;
            var pinch = Vector2.Distance(touches[0].screenPosition, touches[1].screenPosition);
            rig.Pan(centroid - lastCentroid);
            if (lastPinch > 1f && pinch > 1f) rig.Zoom(lastPinch / pinch, centroid);
            lastCentroid = centroid;
            lastPinch = pinch;
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || kb.ctrlKey.isPressed) return;
            if (kb.digit1Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Iso);
            if (kb.digit2Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Front);
            if (kb.digit3Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Back);
            if (kb.digit4Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Left);
            if (kb.digit5Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Right);
            if (kb.digit6Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Top);
            if (kb.digit7Key.wasPressedThisFrame) rig.SetPreset(ViewPreset.Bottom);
            if (kb.fKey.wasPressedThisFrame) rig.Fit();
            if (kb.pKey.wasPressedThisFrame) rig.ToggleProjection();
            if (kb.f11Key.wasPressedThisFrame) AppSettings.ToggleFullscreen();
        }
    }
}
