using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerGunAimConstraint))]
    public sealed class PlayerCursorAim : MonoBehaviour
    {
        private const float FacingDeadZone = 0.05f;

        private PlayerGunAimConstraint _aim;
        private PlayerRigFacing _facing;
        private Transform _target;

        private void Awake()
        {
            _aim = GetComponent<PlayerGunAimConstraint>();
            _facing = GetComponentInParent<PlayerRigFacing>();
            _target = _aim.data.Cursor;
        }

        private void Update()
        {
            var camera = Camera.main;
            var mouse = Mouse.current;
            if (!camera || mouse == null || !_facing || !_target)
            {
                _aim.weight = 0f;
                return;
            }

            Vector3 origin = _facing.transform.position;
            Ray ray = camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.forward, origin).Raycast(ray, out float distance))
            {
                _aim.weight = 0f;
                return;
            }

            Vector3 cursor = ray.GetPoint(distance);
            float horizontal = cursor.x - origin.x;
            if (Mathf.Abs(horizontal) > FacingDeadZone)
                _facing.SetFacingRight(horizontal > 0f);

            _target.position = cursor;
            _aim.weight = 1f;
        }

        private void OnDisable() => _aim.weight = 0f;
    }
}
