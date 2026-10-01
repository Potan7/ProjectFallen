using UnityEngine;

namespace Runtime.Game.Presentation
{
    public sealed class DiceRollContact : MonoBehaviour
    {
        public Collider LandingCollider { get; set; }
        public bool HasLanded { get; private set; }
        public bool IsGrounded { get; private set; }

        public void ResetContact()
        {
            HasLanded = false;
            IsGrounded = false;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.collider == LandingCollider)
            {
                HasLanded = true;
                IsGrounded = true;
            }
        }

        private void OnCollisionStay(Collision collision)
        {
            if (collision.collider == LandingCollider)
                IsGrounded = true;
        }

        private void OnCollisionExit(Collision collision)
        {
            if (collision.collider == LandingCollider)
                IsGrounded = false;
        }
    }
}
