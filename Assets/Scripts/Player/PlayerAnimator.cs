using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerAnimator : MonoBehaviour
    {
        private static readonly int HorizontalSpeedParameter = Animator.StringToHash("HorizontalSpeed");
        private static readonly int IsGroundedParameter = Animator.StringToHash("IsGrounded");
        private static readonly int IsStableGroundedParameter = Animator.StringToHash("IsStableGrounded");
        private static readonly int WalkingSpeedParameter = Animator.StringToHash("WalkingSpeed");
        private static readonly int WalkDirectionParameter = Animator.StringToHash("WalkDirection");

        [SerializeField] private Animator _animator;
        [SerializeField, Min(0f)] private float _walkingSpeedMultiplier = 1f;

        private PlayerController _controller;
        private RigidbodyMotor2D _motor;
        private Rigidbody2D _body;
        private PlayerRigFacing _facing;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _motor = GetComponent<RigidbodyMotor2D>();
            _body = GetComponent<Rigidbody2D>();
            if (_animator != null)
                _facing = _animator.GetComponent<PlayerRigFacing>();
        }

        private void Update()
        {
            if (_animator == null)
                return;

            float horizontalVelocity = _body.linearVelocity.x;
            float horizontalSpeed = Mathf.Abs(horizontalVelocity);
            if (horizontalSpeed > 0f)
            {
                bool facingRight = _facing != null && _facing.FacingRight;
                bool walkingForward = (horizontalVelocity > 0f) == facingRight;
                _animator.SetFloat(WalkDirectionParameter, walkingForward ? 1f : -1f);
            }

            bool grounded = _motor.HasGround;
            float referenceSpeed = Mathf.Max(_controller.GroundSpeed, 0.1f);
            _animator.SetFloat(HorizontalSpeedParameter, horizontalSpeed);
            _animator.SetBool(IsGroundedParameter, grounded);
            _animator.SetBool(IsStableGroundedParameter, grounded && _controller.IsStable);
            _animator.SetFloat(WalkingSpeedParameter, horizontalSpeed / referenceSpeed * _walkingSpeedMultiplier);
        }
    }
}
