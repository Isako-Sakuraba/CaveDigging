using UnityEngine;

namespace Game.Input
{
    public readonly struct ButtonState
    {
        public bool Pressed { get; }
        public bool Held { get; }
        public bool Released { get; }

        public ButtonState(bool pressed, bool held, bool released)
        {
            Pressed = pressed;
            Held = held;
            Released = released;
        }
    }

    public interface IInputService
    {
        Vector2 Move { get; }
        ButtonState Primary { get; }
        ButtonState Jump { get; }
        ButtonState Glowstick { get; }
        ButtonState Flashlight { get; }
    }
}
