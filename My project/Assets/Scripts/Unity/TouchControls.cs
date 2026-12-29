using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RocketSim.Unity
{
    // Fingers on a phone or tablet: swiping, pinching and buttons that are held down.
    public sealed partial class SimulationManager
    {
        private enum Pad { Left, Right, Less, More }
        private const float TapDistance = 12;
        // Fingers on the screen, in GUI pixels from the upper left corner.
        private readonly List<Vector2> touches = new List<Vector2>();
        private readonly Rect[] pads = new Rect[4];
        private bool touchUsed, swipeAllowed, swiping, pinching;
        private int lastTouchCount;
        private Vector2 lastTouchCenter, touchStart;
        private float lastTouchSpread;

        // Large buttons in a simple layout for small screens.
        private bool Compact => touchUsed || Application.isMobilePlatform;
        private static float CompactScale => Mathf.Min(Screen.width, Screen.height) / 400f;

        private void ReadTouches()
        {
            touches.Clear();
            var screen = Touchscreen.current;
            if (screen == null) return;
            foreach (var touch in screen.touches)
                if (touch.press.isPressed) { var place = touch.position.ReadValue(); touches.Add(new Vector2(place.x, Screen.height - place.y)); }
            touchUsed |= touches.Count > 0;
        }
        // Movement of the fingers since the last frame; false when a finger was just added or removed.
        private bool TouchMoved(out Vector2 center, out Vector2 moved, out float spread)
        {
            center = moved = Vector2.zero; spread = 1;
            if (touches.Count > 0) { foreach (var touch in touches) center += touch; center /= touches.Count; }
            float size = touches.Count > 1 ? Mathf.Max(1, (touches[0] - touches[1]).magnitude) : 1; bool same = touches.Count > 0 && touches.Count == lastTouchCount;
            if (same) { moved = center - lastTouchCenter; spread = size / lastTouchSpread; }
            else touchStart = center;
            lastTouchCount = touches.Count; lastTouchCenter = center; lastTouchSpread = size;
            return same;
        }

        private bool IsHeld(Pad pad)
        {
            var area = pads[(int)pad];
            if (!Compact || area.width <= 0) return false;
            if (touches.Exists(area.Contains)) return true;
            var mouse = Mouse.current;
            if (touches.Count > 0 || mouse == null || !mouse.leftButton.isPressed) return false;
            var place = mouse.position.ReadValue(); return area.Contains(new Vector2(place.x, Screen.height - place.y));
        }
        // 1 = to the right, -1 = to the left.
        private int TurnInput
        {
            get
            {
                var keys = Keyboard.current; bool right = keys != null && keys.eKey.isPressed || IsHeld(Pad.Right), left = keys != null && keys.qKey.isPressed || IsHeld(Pad.Left);
                return (right ? 1 : 0) - (left ? 1 : 0);
            }
        }
        private int ThrottleInput
        {
            get
            {
                var keys = Keyboard.current; bool more = keys != null && keys.iKey.isPressed || IsHeld(Pad.More), less = keys != null && keys.kKey.isPressed || IsHeld(Pad.Less);
                return (more ? 1 : 0) - (less ? 1 : 0);
            }
        }

        // One finger moves the view of the flight, two fingers zoom.
        private void HandleCameraTouches()
        {
            int before = lastTouchCount;
            bool moved = TouchMoved(out var center, out var delta, out float spread);
            if (before == 0) { swiping = false; swipeAllowed = !hudPanels.Exists(p => p.Contains(center)); }
            if (!moved || !swipeAllowed) return;
            if (touches.Count > 1) { cameraZoom = Mathf.Clamp(cameraZoom / spread, MinZoom, MaxZoom); return; }
            swiping |= (center - touchStart).magnitude > TapDistance;
            if (!swiping || before > 1) return;
            if (showMap) mapFollowRocket = false; else followRocket = false;
            PanCamera(new Vector2(delta.x, -delta.y));
        }
        // Two fingers move and zoom the grid; one finger works like the mouse.
        private void HandleBuilderTouches()
        {
            bool moved = TouchMoved(out var center, out var delta, out float spread);
            if (touches.Count == 0) { pinching = false; return; }
            if (touches.Count < 2) return;
            if (!pinching) { if (partDrag != null) CancelPartDrag(); pinching = true; panningBuilder = selectingParts = false; pressedPart = null; }
            if (!moved) return;
            builderCenter += new Vector2(-delta.x, delta.y) / (builderScale * builderZoom);
            ZoomBuilder(spread, center / builderScale);
        }
    }
}
