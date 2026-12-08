using Game.Infrastructure;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Input
{
    public sealed class InputService : MonoBehaviour, IInputService, IBootstrapable
    {
        private GameInputActions _actions;

        public Vector2 Move => _actions.Gameplay.Move.ReadValue<Vector2>();
        public ButtonState Primary => ReadButton(_actions.Gameplay.Primary);

        public ButtonState Jump => ReadButton(_actions.Gameplay.Jump);
        public ButtonState Glowstick => ReadButton(_actions.Gameplay.Glowstick);
        public ButtonState Flashlight => ReadButton(_actions.Gameplay.Flashlight);

        private static ButtonState ReadButton(InputAction action) =>
            new ButtonState(action.WasPressedThisFrame(), action.IsPressed(), action.WasReleasedThisFrame());

        private void Awake() => _actions = new GameInputActions();
        private void OnEnable() => _actions.Gameplay.Enable();
        private void OnDisable() => _actions.Gameplay.Disable();

        internal void SetGameplayEnabled(bool enabled)
        {
            if (enabled)
                _actions.Gameplay.Enable();
            else
                _actions.Gameplay.Disable();
        }

        public void Bootstrap() => ServiceLocator.Register<IInputService>(this);

        private void OnDestroy()
        {
            ServiceLocator.Unregister<IInputService>(this);
            _actions?.Dispose();
        }
    }
}
