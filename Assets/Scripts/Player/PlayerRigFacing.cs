using System;
using UnityEngine;

namespace Game.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerRigFacing : MonoBehaviour
    {
        [Serializable]
        private struct LimbRenderers
        {
            public SpriteRenderer Left;
            public SpriteRenderer Right;
        }

        [SerializeField] private LimbRenderers[] _limbs;

        private Quaternion _leftFacingRotation;

        internal bool FacingRight { get; private set; }

        private void Awake() => _leftFacingRotation = transform.localRotation;

        internal void SetFacingRight(bool facingRight)
        {
            if (FacingRight == facingRight)
                return;

            FacingRight = facingRight;
            // Turn the animation rig around its vertical axis while keeping its scale positive.
            transform.localRotation = facingRight
                ? _leftFacingRotation * Quaternion.AngleAxis(180f, Vector3.up)
                : _leftFacingRotation;

            foreach (var limb in _limbs)
                (limb.Left.sortingOrder, limb.Right.sortingOrder) = (limb.Right.sortingOrder, limb.Left.sortingOrder);
        }
    }
}
