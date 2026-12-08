using UnityEngine;

namespace Game.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class Glowstick : MonoBehaviour
    {
        private Rigidbody2D _body;

        private void Awake() => _body = GetComponent<Rigidbody2D>();

        public void Launch(Vector2 velocity) => _body.linearVelocity = velocity;
    }
}
