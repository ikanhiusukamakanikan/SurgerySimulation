using UnityEngine;

namespace Surgery
{
    [CreateAssetMenu(menuName="Surgery/DCL Scenario Profile")]
    public sealed class DclScenarioProfile : ScriptableObject
    {
        [Header("Patient breathing (illustrative, world metres)")]
        public DclBreathingSettings breathing = new DclBreathingSettings();
        [Header("Contact based finger retraction (prototype, metres)")]
        public DclRetractionSettings contactRetraction = new DclRetractionSettings();
        public string rubricVersion="prototype-1";
        public string assessmentRubricVersion="prototype-3-free-assessment";
        [Header("Safety incidents and assessment score deductions")]
        public DclPenaltyProfile penaltyProfile;
        [Header("Incision measures in metres; prototype values")]
        [Tooltip("Scored incision length in metres: 0.20 = 20 cm. Set 0 to use the full landmark-to-landmark span. Configure before starting Play.")]
        [Min(0)] public float incisionLength=0.20f;
        [Tooltip("Shift the incision centre along the midline in metres. Positive is toward the xiphoid; negative toward the pubis. Clamped to the calibrated abdomen.")]
        public float incisionCenterOffset;
        [Tooltip("Reserved per-mesh vertex allowance for the scored skin patch during overlapping scalpel strokes. Still capped by Surgery Cutting System's per-mesh and runtime limits.")]
        [Min(1024)] public int incisionVertexBudget=32000;
        [Min(0.001f)] public float sampleSpacing=0.005f;
        [Min(0.001f)] public float corridor=0.01f;
        [Tooltip("Extra allowance around the incision guide, in metres. Applies to coverage, precision and off-corridor detection. 0.01 = an extra 1 cm.")]
        [Range(0,0.03f)] public float incisionDetectionOffset=0.01f;
        [Tooltip("Extra blade-to-skin contact reach for the phase 1 skin patch. Helps tilted/tangent blades commit a real cut. 0.006 = 6 mm.")]
        [Range(0,0.015f)] public float incisionContactOffset=0.006f;
        public float IncisionAcceptanceRadius=>Mathf.Max(0.001f,corridor)+Mathf.Max(0,incisionDetectionOffset);
        [Range(0.5f,1)] public float requiredCoverage=0.95f;
        [Min(0.001f)] public float maximumGap=0.01f;
        [Min(0)] public float fullCreditDeviation=0.002f;
        [Min(0.003f)] public float zeroCreditDeviation=0.015f;
        [Range(0,0.025f)] public float umbilicalDetour=0.012f;
        public void GetIncisionRange(float halfLength,out float start,out float end)
        {
            float span=Mathf.Max(0.001f,halfLength*2);
            float length=incisionLength<=0?span:Mathf.Clamp(incisionLength,Mathf.Min(0.02f,span),span);
            float centre=Mathf.Clamp(incisionCenterOffset,-halfLength+length*0.5f,halfLength-length*0.5f);
            start=centre-length*0.5f;end=centre+length*0.5f;
        }
        [Header("Evacuation; normalized simulation amounts")]
        [Tooltip("Fraction of the initial blood pool that must be cleared. 0.6 = 60%. New bleeding still counts as blood remaining.")]
        [Range(0.01f,1)] public float requiredDrainFraction=0.6f;
        [Tooltip("Optional additional anatomy-visibility requirement. Off allows the drainage target alone to govern liquid clearance.")]
        public bool requireEvacuationVisibility;
        [Range(0,1)] public float requiredVisibility=0.85f;
        public bool DrainageTargetMet(float remainingFraction)=>remainingFraction<=1-Mathf.Clamp(requiredDrainFraction,0.01f,1)+0.00001f;
        [Min(0.1f)] public float completionHold=2;
        [Min(1)] public float fullCreditSeconds=90;
        [Min(2)] public float zeroCreditSeconds=240;
        [Min(0.01f)] public float suctionRate=0.16f;
        [Range(0.003f,0.025f)] public float suctionRadius=0.012f;
        [Tooltip("Half the length of the suction's fenestrated guard along local +Z, in metres.")]
        [Range(0,0.04f)] public float suctionPortHalfLength=0.025f;
        [Tooltip("Extra contact allowance around the suction guard. 0.005 = 5 mm.")]
        [Range(0,0.015f)] public float suctionContactOffset=0.005f;
        [Header("Particle blood simulation")]
        [Tooltip("Initial simulation particles distributed over the abdominal anatomy. Reinitialize after changing.")]
        [Range(384,3072)] public int bloodParticleCount=768;
        [Tooltip("Approximate drops per anatomical region. Uneven spacing, satellite drops and varied amounts create isolated beads and merged patches. Reinitialize after changing.")]
        [Range(4,32)] public int bloodDropsPerRegion=16;
        [Tooltip("Radius of a fluid particle in metres. Neighbours interact through density relaxation and cohesion.")]
        [Range(0.002f,0.005f)] public float bloodParticleRadius=0.0025f;
        [Tooltip("Damping of relative fluid motion. Larger values make the blood more viscous.")]
        [Range(1,60)] public float bloodViscosity=36;
        [Tooltip("Wet adhesion to organ surfaces. Reduces sliding and detachment away from the suction ports.")]
        [Range(0,1)] public float bloodSurfaceAdhesion=0.85f;
        [Tooltip("Distance from the suction guard over which nearby blood is pulled toward the ports.")]
        [Range(0.015f,0.08f)] public float bloodSuctionReach=0.018f;
        [Tooltip("Refresh rate of the visual surface reconstructed from the moving particles. Physics runs at 60 Hz.")]
        [Range(10,30)] public float bloodSurfaceUpdates=15;
        [Header("Organ blood splatter decals")]
        public bool organBloodDecals=true;
        [Tooltip("Material using a grayscale mask: white leaves blood, black is transparent. Defaults to Resources/SurgeryBlood/Organ Blood Splatter.")]
        public Material bloodDecalMaterial;
        [ColorUsage(true,false)] public Color bloodDecalTint=new Color(0.23f,0.004f,0.009f,0.88f);
        [Tooltip("Total splatter budget. Internal organs receive a first pass before extra clustered splashes.")]
        [Range(0,128)] public int bloodDecalCount=128;
        [Tooltip("Minimum and maximum splatter width in metres. Applied when phase 1 starts.")]
        public Vector2 bloodDecalSize=new Vector2(0.008f,0.045f);
        [Tooltip("Minimum and maximum per-splatter opacity, multiplied by the blood tint alpha.")]
        public Vector2 bloodDecalOpacity=new Vector2(0.55f,1);
        [Header("Organ staining during evacuation")]
        public bool organBloodStaining=true;
        [ColorUsage(false,false)] public Color organBloodTint=new Color(0.38f,0.006f,0.014f,1);
        [Tooltip("Wet red tint strength when phase 1 begins.")]
        [Range(0,1)] public float initialOrganBloodiness=0.5f;
        [Tooltip("Staining left when the required drainage fraction is reached. Follows actual blood removal; new bleeding darkens the organs again.")]
        [Range(0,1)] public float residualOrganBloodiness=0.2f;
        [Range(0,1)] public float bloodOrganSmoothness=0.94f;
        [Header("Access presentation")]
        [Min(0.3f)] public float openingSeconds=4;
        [Range(0.04f,0.13f)] public float openingHalfWidth=0.1f;
        [Range(0.03f,0.15f)] public float cavityDepth=0.085f;
        [Header("Optional replacement art (metres, visual prefabs only)")]
        public GameObject suctionVisualPrefab,clotVisualPrefab,assistantHandVisualPrefab,retractorVisualPrefab;
        public Material assistantGloveMaterial;
        [Range(0,1)] public float assistantHandOpacity=0.5f;
        public Material suctionHoseMaterial;
        public Vector3 suctionPortsLocal=new Vector3(0,0,0.17f);
        [Header("Quest display preference, requested only when supported")]
        public float preferredRefreshRate=72;
        [Header("Four-phase liver-trauma scenario (prototype rubric)")]
        public bool includeHemorrhageControl;
        [Range(1,4)] public int padsPerQuadrant=2;
        [Range(0,6)] public int sparePads=3;
        [Min(0.1f)] public float packingStableSeconds=0.45f;
        [Tooltip("Fraction of the ghost's surface that the pad must cover. Position and rotation are judged by overlap, not an exact pose.")]
        [Range(0.1f,1)] public float minimumPackingOverlap=0.45f;
        [Tooltip("Contact allowance around the ghost pad's thickness, in metres.")]
        [Range(0,0.02f)] public float padContactOffset=0.006f;
        [HideInInspector,Min(0.005f)] public float padPositionTolerance=0.035f;
        [HideInInspector,Range(5,80)] public float padAngleTolerance=45;
        [Min(1)] public float packingFullCreditSeconds=120,packingZeroCreditSeconds=300;
        [Min(1)] public float pringleFullCreditSeconds=60,pringleZeroCreditSeconds=180;
        [Min(0.001f)] public float clampPositionTolerance=0.012f;
        [Range(2,60)] public float clampAngleTolerance=25;
        [Min(0.02f)] public float clampJawLength=0.065f;
        [Min(0.02f)] public float clampJawOpening=0.045f;
        [Range(0.006f,0.025f)] public float preparedPedicleRadius=0.012f;
        [Min(0.2f)] public float responseObservationSeconds=3,releaseObservationSeconds=3;
        [Min(0.1f)] public float assistantOpeningSeconds=0.85f;
        [Min(.1f)] public float omentumFadeSeconds=2;
        [Min(0)] public float initialBleedRate=0.002f,activeBleedRate=0.035f;
        [Header("Replaceable phase 3/4 visuals and calibrated anatomy offsets")]
        public GameObject laparotomyPadVisualPrefab,applierVisualPrefab,bulldogVisualPrefab;
        public GameObject assistantLeftHandPrefab,assistantRightHandPrefab;
        public Vector3 pedicleOffset=new Vector3(0.01f,0.015f,0.035f);
        public Vector3 pedicleRotation=new Vector3(0,0,0);
        public Vector3 liverPackingOffset;
        public float assistantLiverTilt=20;
        public Vector3 assistantLiverOffset=new Vector3(0,0,0.035f);
        public float PackingTimeScore(float seconds)=>TimedScore(seconds,packingFullCreditSeconds,packingZeroCreditSeconds);
        public float PringleTimeScore(float seconds)=>TimedScore(seconds,pringleFullCreditSeconds,pringleZeroCreditSeconds);
        static float TimedScore(float seconds,float full,float zero)=>100*Mathf.Clamp01((zero-seconds)/Mathf.Max(1,zero-full));
        public float TimeScore(float seconds)=>100*Mathf.Clamp01((zeroCreditSeconds-seconds)/Mathf.Max(1,zeroCreditSeconds-fullCreditSeconds));
        public float Accuracy(float deviation)=>Mathf.Clamp01((zeroCreditDeviation-deviation)/Mathf.Max(0.0001f,zeroCreditDeviation-fullCreditDeviation));
    }
    public enum DclPhase { Briefing=0, Incision=1, AssistedOpening=2, Evacuation=3, Debrief=4, Packing=5, Pringle=6 }
    public enum DclLanguage { Indonesian, English }
    public enum DclMode { Training, Assessment }
}
