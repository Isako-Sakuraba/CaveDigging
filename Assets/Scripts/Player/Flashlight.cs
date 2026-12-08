using System;
using Game.Infrastructure;
using Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    public sealed class Flashlight : MonoBehaviour
    {
        [SerializeField] private Transform _flashlight;
        [SerializeField, Min(0f)] private float _aimSpeed = 16f;

        private IInputService _input;

        public bool IsOn => _flashlight && _flashlight.gameObject.activeSelf;
        public event Action<bool> Toggled;

        private void Awake()
        {
            if (_flashlight)
                _flashlight.gameObject.SetActive(false);
        }

        private void Start() => _input = ServiceLocator.Get<IInputService>();

        private void Update()
        {
            if (!_flashlight || !_input.Flashlight.Pressed)
                return;

            bool isOn = !IsOn;
            _flashlight.gameObject.SetActive(isOn);
            Toggled?.Invoke(isOn);
        }

        private void LateUpdate()
        {
            if (!IsOn)
                return;

            Mouse mouse = Mouse.current;
            Camera camera = Camera.main;
            if (mouse == null || !camera)
                return;

            Vector3 origin = _flashlight.position;
            Ray mouseRay = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.forward, origin).Raycast(mouseRay, out float distance))
                return;

            Vector2 aim = mouseRay.GetPoint(distance) - origin;
            if (aim == Vector2.zero)
                return;

            // The 2D spot light points along its local positive Y axis.
            Quaternion target = Quaternion.AngleAxis(Mathf.Atan2(-aim.x, aim.y) * Mathf.Rad2Deg, Vector3.forward);
            float blend = 1f - Mathf.Exp(-_aimSpeed * Time.deltaTime);
            _flashlight.rotation = Quaternion.Slerp(_flashlight.rotation, target, blend);
        }
    }
}
