using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Surgery
{
    [Serializable] public sealed class DclSessionEvent
    {public float time;public string phase,action,target,value;}
    [Serializable] public sealed class DclSessionReport
    {
        public string sessionId,rubric,mode,language;
        public bool complete,assisted,eventsTruncated;
        public bool submitted,allStepsComplete,pringleApplied,responseObserved,compressionPerformed,clampReleased,residualEvacuationComplete;
        public float rawScore,orderScoreDeduction,placementScoreDeduction;
        public string[] missingSteps=Array.Empty<string>();
        public int hints,disposedClots;
        public float incisionScore,coverage,deviationMm,precision,evacuationSeconds,aspirationSeconds,removedFraction,evacuationScore,combinedScore,elapsedSeconds;
        public Vector3 framePosition;
        public Quaternion frameRotation;
        public Vector3[] incisionTrace,referenceCurve;
        public string configuration;
        public string liquidUnits="normalized simulation units";
        public int pocketCount=6,clotCount=4;
        public bool fourPhase,evacuationComplete,packingComplete,pringleComplete,compressionEffective,clampReturned,temporaryHemorrhageControl;
        public float packingSeconds,packingQuality,packingScore,pringleSeconds,clampPlacementSeconds,occlusionSeconds,clampErrorMm,clampAngleDegrees,pringleScore;
        public float bloodAdded,bloodRemoved,bloodSpilled,bloodRemaining;
        public float residualBloodAtStart,residualBloodRemoved,autoClearedBlood;
        public int clampRejected;
        public int[] packingCounts;
        public DclPadRecord[] padRecords;
        public Vector3 pediclePosition;
        public Quaternion pedicleRotation;
        public string penaltyRubric,penaltyConfiguration,safetyCoverage;
        public int penaltyTotal,safetyIndex=-1;
        public float activeSimulationSeconds;
        public bool stopped;
        public string stoppedPhase,stopReason,stopIncident,stopTarget;
        public float stoppedAt;
        public List<DclPenaltyIncident> penaltyIncidents=new List<DclPenaltyIncident>();
        public List<DclPenaltyAggregate> penaltyAggregates=new List<DclPenaltyAggregate>();
        public DclDetectorCoverage[] detectorCoverage;
        public DclInventoryRecord[] inventory;
        public DclPatient patient;
        public float playerActiveSeconds,assistedAccessSeconds,pauseSeconds,procedureWallSeconds;
        public float[] phaseActiveSeconds=new float[4];
        public List<DclSessionEvent> events=new List<DclSessionEvent>();
    }
    public sealed class DclSessionRecorder
    {
        public DclSessionReport Report {get;private set;}
        public event Action<DclSessionEvent> EventLogged;
        float started;
        public void Begin(DclScenarioProfile profile,DclMode mode,DclLanguage language)
        {started=Time.realtimeSinceStartup;Report=new DclSessionReport{sessionId=Guid.NewGuid().ToString("N"),rubric=mode==DclMode.Assessment&&profile.includeHemorrhageControl?profile.assessmentRubricVersion:profile.rubricVersion,mode=mode.ToString(),language=language.ToString(),configuration=JsonUtility.ToJson(profile)};}
        public void Log(DclPhase phase,string action,string target="",string value="")
        {if(Report!=null){var entry=new DclSessionEvent{time=Time.realtimeSinceStartup-started,phase=phase.ToString(),action=action,target=target,value=value};if(Report.events.Count<20000)Report.events.Add(entry);else Report.eventsTruncated=true;EventLogged?.Invoke(entry);}}
        public void Hint(DclPhase phase,string kind){if(Report==null)return;Report.hints++;Report.assisted=true;Log(phase,"hint",kind);}
        public string Save()
        {
            if(Report==null)return null;
            Report.elapsedSeconds=Time.realtimeSinceStartup-started;
            string folder=Path.Combine(Application.persistentDataPath,"DclSessions");Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,Report.sessionId+".json");File.WriteAllText(path,JsonUtility.ToJson(Report,true));
            File.WriteAllText(Path.Combine(folder,Report.sessionId+".csv"),"session,mode,complete,assisted,incisionScore,coverage,deviationMm,evacuationSeconds,evacuationScore,combinedScore,fourPhase,packingComplete,packingSeconds,packingScore,pringleComplete,clampPlacementSeconds,pringleSeconds,occlusionSeconds,clampErrorMm,clampAngleDegrees,pringleScore,clampReturned,temporaryControl,submitted,allStepsComplete,rawScore,orderScoreDeduction,placementScoreDeduction\n"+
                string.Join(",",Report.sessionId,Report.mode,Report.complete,Report.assisted,Number(Report.incisionScore),Number(Report.coverage),Number(Report.deviationMm),Number(Report.evacuationSeconds),Number(Report.evacuationScore),Number(Report.combinedScore),Report.fourPhase,Report.packingComplete,Number(Report.packingSeconds),Number(Report.packingScore),Report.pringleComplete,Number(Report.clampPlacementSeconds),Number(Report.pringleSeconds),Number(Report.occlusionSeconds),Number(Report.clampErrorMm),Number(Report.clampAngleDegrees),Number(Report.pringleScore),Report.clampReturned,Report.temporaryHemorrhageControl,Report.submitted,Report.allStepsComplete,Number(Report.rawScore),Number(Report.orderScoreDeduction),Number(Report.placementScoreDeduction))+"\n");
            var safety=new StringBuilder("session,activeTime,incident,rule,phase,target,tool,points,severity,duration,resolved,evidence\n");
            foreach(var i in Report.penaltyIncidents)safety.AppendLine(string.Join(",",Report.sessionId,Number(i.started),Csv(i.id),i.rule,i.phase,Csv(i.target),Csv(i.tool),i.points,i.severity,Number(i.duration),i.resolved,Csv(i.evidence)));
            File.WriteAllText(Path.Combine(folder,Report.sessionId+"-penalties.csv"),safety.ToString());
            File.WriteAllText(Path.Combine(folder,Report.sessionId+"-safety.csv"),"session,safetyIndex,penaltyTotal,coverage,stopped,stoppedPhase,stopReason\n"+string.Join(",",Report.sessionId,Report.safetyIndex,Report.penaltyTotal,Report.safetyCoverage,Report.stopped,Report.stoppedPhase,Csv(Report.stopReason))+"\n");
            return path;
        }
        static string Csv(string value)=>"\""+(value??"").Replace("\"","\"\"")+"\"";
        static string Number(float value)=>value.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
    }
}
