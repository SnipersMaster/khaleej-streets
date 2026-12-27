// One input layer for keyboard, mouse and the on-screen touch controls.
// Works with either the legacy Input Manager or the Input System package (whichever the project uses).
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Khaleej
{
    public enum Btn { Enter, Handbrake, Sprint, View, Map, Menu, Action, Nitro, Horn, Gas, Brake, Work, Phone, Mirsal, Flash, Strobe, Radio, Garage, Open, Jump, Weapon, Fire, Aim, Kneel, Prone }

    public static class GameInput
    {
        // written by the HUD's touch controls
        public static Vector2 Joystick;               // x right, y forward (-1..1)
        public static Vector2 TouchLook;              // pixels this frame
        public static bool TouchGas, TouchBrake;
        static readonly bool[] touchHeld = new bool[32], touchDown = new bool[32];
        public static void TouchPress(Btn b) { touchHeld[(int)b] = true; touchDown[(int)b] = true; }
        public static void TouchRelease(Btn b) { touchHeld[(int)b] = false; }
        public static void EndFrame() { for (int i = 0; i < touchDown.Length; i++) touchDown[i] = false; TouchLook = Vector2.zero; }

        public static Vector2 Move
        {
            get
            {
                float x = 0, y = 0;
                if (Typing) return Joystick.sqrMagnitude > .0144f ? Joystick : Vector2.zero;
                if (KeyHeld(KeyCode.D) || KeyHeld(KeyCode.RightArrow)) x += 1;
                if (KeyHeld(KeyCode.A) || KeyHeld(KeyCode.LeftArrow)) x -= 1;
                if (KeyHeld(KeyCode.W) || KeyHeld(KeyCode.UpArrow)) y += 1;
                if (KeyHeld(KeyCode.S) || KeyHeld(KeyCode.DownArrow)) y -= 1;
                var v = new Vector2(x, y);
                if (Joystick.sqrMagnitude > .0144f) v = Joystick;
                return v;
            }
        }

        public static bool Held(Btn b) => touchHeld[(int)b] || KeysFor(b, true);
        public static bool Down(Btn b) => touchDown[(int)b] || KeysFor(b, false);

        /// True while a text box (phone keypad, new message) has keyboard focus: game keys are ignored then.
        public static bool Typing
        {
            get
            {
                var es = UnityEngine.EventSystems.EventSystem.current; var go = es != null ? es.currentSelectedGameObject : null;
                if (go == null) return false; var f = go.GetComponent<UnityEngine.UI.InputField>(); return f != null && f.isFocused;
            }
        }

        static bool KeysFor(Btn b, bool held)
        {
            if (b != Btn.Menu && Typing) return false;
            switch (b)
            {
                case Btn.Enter: return K(KeyCode.E, held) || K(KeyCode.Return, held);
                case Btn.Handbrake: return K(KeyCode.Space, held);
                case Btn.Jump: return K(KeyCode.Space, held);            // on foot; in a car Space is the handbrake
                case Btn.Sprint: return K(KeyCode.LeftShift, held) || K(KeyCode.RightShift, held);
                case Btn.View: return K(KeyCode.V, held) || K(KeyCode.C, held);
                case Btn.Map: return K(KeyCode.M, held) || K(KeyCode.Tab, held);
                case Btn.Menu: return K(KeyCode.Escape, held);
                case Btn.Action: return K(KeyCode.F, held);
                case Btn.Nitro: return K(KeyCode.N, held);
                case Btn.Work: return K(KeyCode.Q, held);
                case Btn.Phone: return K(KeyCode.P, held);
                case Btn.Mirsal: return K(KeyCode.J, held);
                case Btn.Flash: return K(KeyCode.L, held);
                case Btn.Strobe: return K(KeyCode.K, held);
                case Btn.Radio: return K(KeyCode.R, held);
                case Btn.Garage: return K(KeyCode.G, held);
                case Btn.Horn: return K(KeyCode.H, held);
                case Btn.Open: return K(KeyCode.O, held);
                case Btn.Weapon: return K(KeyCode.T, held);
                case Btn.Kneel: return K(KeyCode.X, held);
                case Btn.Prone: return K(KeyCode.Z, held);
                case Btn.Fire: return !OverUi && (held ? MouseHeld(0) : MouseClick);
                case Btn.Aim: return !OverUi && MouseHeld(1);
            }
            return false;
        }
        static bool K(KeyCode k, bool held) => held ? KeyHeld(k) : KeyDown(k);

        /// The fire button as a shot: the touch Fire button fires at once; on PC a left click fires when it is let go,
        /// and only if it was a click (under .35 s and under 12 px of mouse movement), so dragging to turn the camera
        /// never shoots or punches. Read every frame (Combat does) so the press is tracked.
        public static bool FireTap { get { if (Time.frameCount != tapFrame) { tapFrame = Time.frameCount; tapVal = Tap(); } return tapVal; } }
        static int tapFrame = -1; static bool tapVal; static float tapT = -1, tapMove;
        static bool Tap()
        {
            if (touchDown[(int)Btn.Fire]) return true;
            if (DeviceProfile.Touch) return false;
            if (GameManager.MouseLook) return MouseClick;        // pointer captured: the mouse looks without a button, so a click is always a shot
            if (MouseClick && !OverUi) { tapT = 0; tapMove = 0; return false; }
            if (tapT < 0) return false;
            tapT += Time.unscaledDeltaTime; tapMove += MouseDelta.magnitude;
            if (MouseHeld(0)) { if (tapT > .35f || tapMove > 12) tapT = -1; return false; }
            bool ok = tapT < .35f && tapMove < 12; tapT = -1; return ok;
        }
        /// Forget a click in progress (it was used to shoot while aiming).
        public static void CancelTap() => tapT = -1;
        public static bool OverUiNow => OverUi;
        static bool OverUi => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        /// A mouse button held (0 left, 1 right).
        public static bool MouseHeld(int b)
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current; if (m == null) return false; return b == 0 ? m.leftButton.isPressed : m.rightButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(b);
#else
            return false;
#endif
        }

        /// Mouse drag (any button) in pixels, for looking around on PC.
        public static Vector2 MouseDrag
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                var m = Mouse.current;
                if (m == null) return Vector2.zero;
                if (m.leftButton.isPressed || m.rightButton.isPressed) return m.delta.ReadValue();
                return Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetMouseButton(0) || Input.GetMouseButton(1)) return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
                return Vector2.zero;
#else
                return Vector2.zero;
#endif
            }
        }

        /// Raw mouse movement this frame in pixels (no button needed), for aiming.
        public static Vector2 MouseDelta
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 12f;
#else
                return Vector2.zero;
#endif
            }
        }
        /// Left mouse button pressed this frame.
        public static bool MouseClick
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetMouseButtonDown(0);
#else
                return false;
#endif
            }
        }

        public static float Scroll
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.mouseScrollDelta.y;
#else
                return 0f;
#endif
            }
        }

        public static bool KeyHeld(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current; if (kb == null) return false;
            var key = Map(k); return key != Key.None && kb[key].isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(k);
#else
            return false;
#endif
        }
        public static bool KeyDown(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current; if (kb == null) return false;
            var key = Map(k); return key != Key.None && kb[key].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(k);
#else
            return false;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static Key Map(KeyCode k)
        {
            // number row, keypad digits and F1-F12 (choice lists pick with 1-9; the test bench uses the F keys)
            if (k == KeyCode.Alpha0) return Key.Digit0; if (k >= KeyCode.Alpha1 && k <= KeyCode.Alpha9) return Key.Digit1 + (k - KeyCode.Alpha1);   // Input System puts Digit0 after Digit9
            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return Key.Numpad0 + (k - KeyCode.Keypad0);
            if (k >= KeyCode.F1 && k <= KeyCode.F12) return Key.F1 + (k - KeyCode.F1);
            switch (k)
            {
                case KeyCode.W: return Key.W; case KeyCode.A: return Key.A; case KeyCode.S: return Key.S; case KeyCode.D: return Key.D;
                case KeyCode.E: return Key.E; case KeyCode.F: return Key.F; case KeyCode.O: return Key.O; case KeyCode.V: return Key.V; case KeyCode.M: return Key.M;
                case KeyCode.N: return Key.N; case KeyCode.H: return Key.H; case KeyCode.P: return Key.P; case KeyCode.B: return Key.B;
                case KeyCode.C: return Key.C; case KeyCode.Q: return Key.Q; case KeyCode.J: return Key.J; case KeyCode.L: return Key.L;
                case KeyCode.K: return Key.K; case KeyCode.R: return Key.R; case KeyCode.G: return Key.G; case KeyCode.Tab: return Key.Tab;
                case KeyCode.T: return Key.T; case KeyCode.X: return Key.X; case KeyCode.Z: return Key.Z; case KeyCode.I: return Key.I;
                case KeyCode.Backspace: return Key.Backspace; case KeyCode.Insert: return Key.Insert;
                case KeyCode.Comma: return Key.Comma; case KeyCode.Period: return Key.Period; case KeyCode.Slash: return Key.Slash;
                case KeyCode.KeypadEnter: return Key.NumpadEnter; case KeyCode.Backslash: return Key.Backslash;
                case KeyCode.Home: return Key.Home; case KeyCode.End: return Key.End; case KeyCode.PageUp: return Key.PageUp; case KeyCode.PageDown: return Key.PageDown;
                case KeyCode.UpArrow: return Key.UpArrow; case KeyCode.DownArrow: return Key.DownArrow;
                case KeyCode.LeftArrow: return Key.LeftArrow; case KeyCode.RightArrow: return Key.RightArrow;
                case KeyCode.Space: return Key.Space; case KeyCode.Return: return Key.Enter; case KeyCode.Escape: return Key.Escape;
                case KeyCode.LeftShift: return Key.LeftShift; case KeyCode.RightShift: return Key.RightShift;
                case KeyCode.LeftAlt: return Key.LeftAlt; case KeyCode.RightAlt: return Key.RightAlt;
                case KeyCode.LeftControl: return Key.LeftCtrl; case KeyCode.RightControl: return Key.RightCtrl;
            }
            return Key.None;
        }
#endif
    }
}
