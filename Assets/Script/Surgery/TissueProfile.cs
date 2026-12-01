using UnityEngine;

namespace Surgery
{
    [CreateAssetMenu(menuName = "Surgery/Tissue Profile")]
    public sealed class TissueProfile : ScriptableObject
    {
        [Tooltip("Gameplay resistance, not physical mass density. 1 is explicitly uncuttable.")]
        [Range(0, 1)] public float cutResistance = 0.5f;
        [Tooltip("Blade travel in metres needed to start a cut at resistance 0.5.")]
        [Min(0.0001f)] public float requiredTravel = 0.003f;
        [Range(0, 0.02f)] public float maximumIndentation = 0.004f;
        [Min(0.001f)] public float deformationRadius = 0.012f;
        [Min(1)] public float springStiffness = 110;
        [Min(0)] public float damping = 20;
        [Range(0, 1)] public float tangentialDrag = 0.15f;
        [Tooltip("Thickness used for cut walls on open surface meshes. Closed meshes get filled cut faces.")]
        [Range(0, 0.01f)] public float surfaceThickness = 0.0015f;
        [Min(1)] public float massDensity = 1000;
        public Material interiorMaterial;
        [Header("Bleeding (visual effect, not a physiological model)")]
        public BloodFlow bloodFlow = BloodFlow.None;
        [Range(0, 2)] public float bleedingMultiplier = 1;
        public bool CanCut => cutResistance < 0.999f;
        public float TravelThreshold => requiredTravel * Mathf.Lerp(0.2f, 3f, cutResistance);
    }
}
