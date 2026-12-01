using UnityEngine;

namespace Surgery
{
    /// <summary>Unity sends particle collision callbacks to the emitting object's components.</summary>
    [AddComponentMenu("")]
    public sealed class BloodDropletCollision : MonoBehaviour
    {
        SurgeryBloodSystem owner;
        ParticleSystem particles;
        internal void Initialize(SurgeryBloodSystem system, ParticleSystem source) { owner = system; particles = source; }
        void OnParticleCollision(GameObject other) { if (owner) owner.ReceiveCollisions(particles, other); }
    }
}
