using System;
using UnityEngine;

namespace Surgery
{
    public enum DclPenaltyKind
    {
        MajorVessel=1, BowelPerforation=2, OrganTear=3, VesselInjury=4, WrongClamp=5,
        ForbiddenPacking=6, EarlyRelease=7, UncontrolledDeclaration=8, LostPacking=9,
        ProlongedOcclusion=10, PadPlacement=11, ExcessPad=12, MissingQuadrant=13,
        RejectedClamp=14, ObstructedSuction=15, ClotDisposal=16, OffCorridor=17,
        ClampLeftClosed=18, InventoryMismatch=19, BileDuctInjury=20,
        PackingBeforeEvacuation=21, ClampBeforePacking=22, ClampBeforeEvacuation=23
    }
    [Serializable] public sealed class DclPenaltyRule
    {
        public DclPenaltyKind kind;
        [Min(0)] public int points;
        [Range(1,4)] public int severity;
        public bool enabled=true;
    }
    [CreateAssetMenu(menuName="Surgery/DCL Penalty Profile")]
    public sealed class DclPenaltyProfile : ScriptableObject
    {
        public string version="prototype-penalties-3";
        public bool enabled=true;
        [Header("Assessment sequence deductions from final task score")]
        [Min(0)] public float packingOrderScoreDeduction=10,clampPackingScoreDeduction=20,clampEvacuationScoreDeduction=30;
        [Tooltip("Scenario time, NOT a clinical safe ischemia limit.")]
        [Min(1)] public float occlusionWarningSeconds=90,occlusionPenaltySeconds=120,occlusionStepSeconds=30;
        [Min(0)] public int maximumOcclusionPoints=20;
        [Min(0.1f)] public float suctionGraceSeconds=2,suctionClearSeconds=0.5f,packingRepositionSeconds=3;
        [Min(0.1f)] public float newIncisionStrokeGap=0.45f;
        [Header("Geometric injury prototype; not force/physiology measurements")]
        [Min(0.000001f)] public float minimumInjuryArea=0.000002f;
        [Min(0.001f)] public float woundMergeMetres=0.015f;
        [Min(0.001f)] public float wrongClampContactTolerance=0.008f;
        [Range(8,128)] public int maximumInjuryTargets=64;
        [Range(4,32)] public int maximumInjuryVisuals=12;
        [Min(0)] public float secondaryBleedRate=0.04f;
        public DclPenaltyRule[] rules=Defaults();
        public DclPenaltyRule Rule(DclPenaltyKind kind)
        {if(rules!=null)foreach(var r in rules)if(r!=null&&r.kind==kind)return r;return null;}
        public static DclPenaltyRule[] Defaults()
        {
            int[] points={40,35,25,20,25,20,15,2,10,5,1,1,2,1,1,1,2,2,2,30,5,15,25};
            int[] severity={4,4,3,3,4,3,3,3,3,2,1,1,2,2,1,1,2,3,2,4,2,3,4};
            var result=new DclPenaltyRule[points.Length];
            for(int i=0;i<result.Length;i++)result[i]=new DclPenaltyRule{kind=(DclPenaltyKind)(i+1),points=points[i],severity=severity[i]};
            return result;
        }
    }
}
