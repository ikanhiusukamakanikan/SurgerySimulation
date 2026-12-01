using UnityEngine;

namespace Surgery
{
    public enum DclInjuryType { SolidOrgan, Vessel, MajorVessel, Bowel, BileDuct }
    /// <summary>Explicit risk identity overrides automatic anatomy names. No damage is inferred from a touch.</summary>
    [DisallowMultipleComponent]
    public sealed class DclInjuryReceiver : MonoBehaviour
    {
        public DclInjuryType injuryType;
        [Tooltip("Only enable after supplying the appropriate treatment in this case.")]
        public bool treatmentAvailable;
        [Tooltip("Prototype bowel wall used to require a committed full-depth cut, not a serosal touch.")]
        [Min(0.0005f)] public float wallThickness=0.003f;
        public BloodFlow flow=BloodFlow.Oozing;
        [Min(0)] public float bleedMultiplier=1;
    }
    public sealed class DclForbiddenPackingZone
    {
        public Transform frame;
        public Vector3 center,size;
        public bool Contains(Vector3 point)
        {var p=frame.InverseTransformPoint(point)-center;return Mathf.Abs(p.x)<size.x*0.5f&&Mathf.Abs(p.y)<size.y*0.5f&&Mathf.Abs(p.z)<size.z*0.5f;}
    }
}
