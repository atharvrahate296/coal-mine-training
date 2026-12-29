using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Gyroscope = UnityEngine.InputSystem.Gyroscope;

namespace CoalMineVR.Scenarios.UI
{
    /// <summary>
    /// Look and select, the same way as Scenarios 1 and 2: drag or gyroscope to look around, tap or
    /// click an object to use it, or aim the screen center at it and press F, Space or Enter.
    /// </summary>
    public sealed class ScenarioInput : IDisposable
    {
        private const float MaxYaw = 110f;
        private const float MaxPitch = 40f;
        private const float DragPixelsSquared = 400f;
        private const float Reach = 8f;
        // Scenario 2 stops the gyroscope while a question is open. Here it stays on, but gentle.
        private const float GyroWhileReading = 0.35f;

        private readonly Camera camera;
        private readonly Func<Vector2, bool> isOverOverlay;
        private readonly float lookSensitivity;
        private readonly Gyroscope gyro;
        private readonly bool gyroEnabledHere;
        private readonly Dictionary<Collider, ScenarioButton3D> targets = new Dictionary<Collider, ScenarioButton3D>();

        private ScenarioButton3D focused;
        private Vector2 downPosition;
        private bool down, dragged, blocked, recentering;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public event Action<ScenarioButton3D> Selected;

        public ScenarioInput(Camera camera, Func<Vector2, bool> isOverOverlay, bool useGyro, float lookSensitivity)
        {
            this.camera = camera;
            this.isOverOverlay = isOverOverlay;
            this.lookSensitivity = lookSensitivity;
            if (!useGyro) return;

            gyro = Gyroscope.current;
            if (gyro != null && !gyro.enabled)
            {
                InputSystem.EnableDevice(gyro);
                gyroEnabledHere = true;
            }
        }

        public void Dispose()
        {
            if (gyroEnabledHere && gyro.added && gyro.enabled) InputSystem.DisableDevice(gyro);
        }

        public void SetTargets(IReadOnlyList<ScenarioButton3D> buttons)
        {
            targets.Clear();
            focused = null;
            for (int i = 0; i < buttons.Count; i++) targets[buttons[i].Collider] = buttons[i];
        }

        /// <summary>Turns the view back to the panel.</summary>
        public void Recenter()
        {
            recentering = true;
        }

        /// <param name="interactive">False while a panel is moving: looking still works, selecting does not.</param>
        public void Tick(float deltaTime, bool interactive)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame) Recenter();

            ApplyGyro(deltaTime);
            ScenarioButton3D tapped = HandlePointer();
            if (recentering) StepRecenter(deltaTime);

            UpdateFocus(interactive);
            if (!interactive) return;

            bool confirm = keyboard != null && (keyboard.fKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ||
                                                keyboard.enterKey.wasPressedThisFrame);
            ScenarioButton3D chosen = tapped ?? (confirm ? focused : null);
            if (chosen == null || !chosen.Selectable) return;
            focused = null;
            Selected?.Invoke(chosen);
        }

        // Returns the button under a completed tap.
        private ScenarioButton3D HandlePointer()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null) return null;
            Vector2 position = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                down = true;
                dragged = false;
                downPosition = position;
                blocked = isOverOverlay(position);
            }
            if (down && pointer.press.isPressed)
            {
                if ((position - downPosition).sqrMagnitude > DragPixelsSquared) dragged = true;
                if (dragged && !blocked)
                {
                    recentering = false;
                    Vector2 delta = pointer.delta.ReadValue() * lookSensitivity * (1080f / Mathf.Max(1, Screen.width));
                    Look(-delta.x, delta.y);
                }
            }
            if (!down || !pointer.press.wasReleasedThisFrame) return null;

            down = false;
            return dragged || blocked ? null : ButtonAt(camera.ScreenPointToRay(position));
        }

        private void ApplyGyro(float deltaTime)
        {
            if (gyro == null || !gyro.enabled || recentering) return;
            Vector3 speed = gyro.angularVelocity.ReadValue();
            if (speed.sqrMagnitude < 0.0009f) return;

            float scale = Mathf.Rad2Deg * deltaTime * GyroWhileReading;
            switch (Screen.orientation)
            {
                case ScreenOrientation.LandscapeLeft: Look(-speed.x * scale, speed.y * scale); break;
                case ScreenOrientation.LandscapeRight: Look(speed.x * scale, -speed.y * scale); break;
                case ScreenOrientation.PortraitUpsideDown: Look(speed.y * scale, speed.x * scale); break;
                default: Look(-speed.y * scale, -speed.x * scale); break;
            }
        }

        private void Look(float yaw, float pitch)
        {
            Yaw = Mathf.Clamp(Yaw + yaw, -MaxYaw, MaxYaw);
            Pitch = Mathf.Clamp(Pitch + pitch, -MaxPitch, MaxPitch);
        }

        private void StepRecenter(float deltaTime)
        {
            float blend = 1f - Mathf.Exp(-10f * deltaTime);
            Yaw = Mathf.Lerp(Yaw, 0f, blend);
            Pitch = Mathf.Lerp(Pitch, 0f, blend);
            if (Mathf.Abs(Yaw) + Mathf.Abs(Pitch) > 0.05f) return;
            Yaw = Pitch = 0f;
            recentering = false;
        }

        // The focused button rises: the one under a finger or mouse, otherwise the one at the screen center.
        private void UpdateFocus(bool interactive)
        {
            ScenarioButton3D next = null;
            if (interactive && !dragged)
            {
                Pointer pointer = Pointer.current;
                bool usePointer = pointer != null && (down || pointer is Mouse);
                Vector2 position = usePointer ? pointer.position.ReadValue() : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                if (!usePointer || !isOverOverlay(position)) next = ButtonAt(camera.ScreenPointToRay(position));
            }
            if (!down) dragged = false;
            if (next != null && !next.Selectable) next = null;
            if (next == focused) return;

            if (focused != null && focused.State == ScenarioButtonState.Hover) focused.SetState(ScenarioButtonState.Idle);
            if (next != null) next.SetState(ScenarioButtonState.Hover);
            focused = next;
        }

        private ScenarioButton3D ButtonAt(Ray ray)
        {
            RaycastHit hit;
            ScenarioButton3D button;
            return Physics.Raycast(ray, out hit, Reach) && targets.TryGetValue(hit.collider, out button) ? button : null;
        }
    }
}
