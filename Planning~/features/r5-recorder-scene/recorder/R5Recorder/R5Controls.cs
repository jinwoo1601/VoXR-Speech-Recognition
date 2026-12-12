// ============================================================================
// Purpose:  The recorder's controller buttons as Input System actions on generic
//           XR controller usages, which the host's Oculus Touch profile drives
// Layer:    Assets.R5Recorder (host copy; not part of the package)
// Owns:     R5Controls (class)
// Depends:  Unity.InputSystem
// ============================================================================
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace R5Recorder
{
    // Right stick: move (up and down) and change (left and right). A: confirm.
    // B: redo, or back. Right trigger: Done. Y: end the session (twice). X: recenter.
    sealed class R5Controls : IDisposable
    {
        const float Press = 0.6f;
        const float Release = 0.3f;

        readonly InputAction _stick = new InputAction("Stick", InputActionType.Value,
            "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2");
        readonly InputAction _confirm = Button("Confirm", "<XRController>{RightHand}/{PrimaryButton}");
        readonly InputAction _back = Button("Back", "<XRController>{RightHand}/{SecondaryButton}");
        readonly InputAction _done = Button("Done", "<XRController>{RightHand}/{TriggerButton}");
        readonly InputAction _end = Button("End", "<XRController>{LeftHand}/{SecondaryButton}");
        readonly InputAction _recenter = Button("Recenter", "<XRController>{LeftHand}/{PrimaryButton}");
        int _heldX;
        int _heldY;

        public R5Controls()
        {
            foreach (InputAction action in All())
                action.Enable();
        }

        public bool Confirm => _confirm.WasPressedThisFrame();
        public bool Back => _back.WasPressedThisFrame();
        public bool Done => _done.WasPressedThisFrame();
        public bool End => _end.WasPressedThisFrame();
        public bool Recenter => _recenter.WasPressedThisFrame();

        // -1, 0 or 1, once per deflection of the stick; up is 1.
        public int StepX { get; private set; }
        public int StepY { get; private set; }

        // Once per frame, before reading StepX and StepY.
        public void Update()
        {
            Vector2 v = _stick.ReadValue<Vector2>();
            StepX = Step(v.x, Mathf.Abs(v.x) > Mathf.Abs(v.y), ref _heldX);
            StepY = Step(v.y, Mathf.Abs(v.y) >= Mathf.Abs(v.x), ref _heldY);
        }

        public void Dispose()
        {
            foreach (InputAction action in All())
            {
                action.Disable();
                action.Dispose();
            }
        }

        static int Step(float value, bool dominant, ref int held)
        {
            if (held != 0)
            {
                if (Mathf.Abs(value) < Release)
                    held = 0;
                return 0;
            }
            if (!dominant || Mathf.Abs(value) < Press)
                return 0;
            held = value > 0 ? 1 : -1;
            return held;
        }

        static InputAction Button(string name, string binding) =>
            new InputAction(name, InputActionType.Button, binding);

        InputAction[] All() => new[] { _stick, _confirm, _back, _done, _end, _recenter };
    }
}
