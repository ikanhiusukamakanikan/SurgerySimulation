using System;
using System.Collections;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.XR;

namespace Surgery
{
    [DefaultExecutionOrder(200),DisallowMultipleComponent]
    public sealed class DclScenarioController : MonoBehaviour
    {
        public SurgeryCuttingSystem cuttingSystem;
        public ScalpelCutter scalpel;
        public DclPlayerMovement playerMovement;
        public DclScenarioProfile profile;
        public DclMode mode=DclMode.Training;
        public DclLanguage language=DclLanguage.Indonesian;
        public bool guidance=true,openingLabels=true,openingDemonstration=true;
        public bool Ready {get;private set;}
        public DclPhase Phase {get;private set;}=DclPhase.Briefing;
        public AbdominalAccessController Access {get;private set;}
        public MidlineIncisionEvaluator Evaluator {get;private set;}
        public CavityBloodReservoir Reservoir {get;private set;}
        public DclTools Tools {get;private set;}
        public DclSessionRecorder Recorder {get;private set;}
        public DclHemorrhageProcedure Trauma {get;private set;}
        public DclPenaltyMonitor Penalties {get;private set;}
        public DclInjurySystem Injuries {get;private set;}
        public DclAssessmentProcedure Assessment {get;private set;}
        public DclContactRetraction Retraction {get;private set;}
        public DclPatientBreathing Breathing {get;private set;}
        public bool FreeAssessment=>mode==DclMode.Assessment&&Assessment!=null&&Assessment.Opened&&Phase!=DclPhase.Briefing&&Phase!=DclPhase.Debrief;
        public bool Stopped {get;private set;}
        public string StopReason {get;private set;}
        public string StopTarget {get;private set;}
        public bool ClinicalActive=>Ready&&!Paused&&!Stopped&&!restartPending&&Time.unscaledDeltaTime<=0.25f&&Phase!=DclPhase.Briefing&&Phase!=DclPhase.Debrief;
        public bool FourPhase=>Trauma!=null;
        bool AnyToolHeld=>Tools.AnyHeld||scalpel.IsHeld||(Trauma!=null&&Trauma.AnyHeld);
        public float EvacuationSeconds {get;private set;}
        public float AspirationSeconds {get;private set;}
        public float IncisionSeconds {get;private set;}
        public float PlayerSeconds=>IncisionSeconds+EvacuationSeconds+(Trauma?.PackingSeconds??0)+(Trauma?.PringleSeconds??0);
        public bool AnyInstrumentHeld=>AnyToolHeld;
        public DclProcedureUi View=>ui;
#if UNITY_EDITOR
        [NonSerialized] public bool bypassUiForChecks;
#endif
        bool InterfaceLocked {
            get {
#if UNITY_EDITOR
                if(bypassUiForChecks)return false;
#endif
                return interfaceLocked;
            }
        }
        public bool Paused=>manualPause||!focused||!tracking||resumeBlocked||InterfaceLocked;
        public string LastReportPath {get;private set;}
        public string SetupError {get;private set;}
        DclArt art;
        DclProcedureUi ui;
        DclGuidance visualGuidance;
        GameObject root;
        float openingTime,completionTime,nextVisualUpdate,hintUntil;
        float protectedSeconds,liquidVisualTime;
        int hintLevel,oldGrowth;
        string hintKey;
        bool manualPause,focused=true,tracking=true,restartPending;
        bool interfaceLocked=true;
        float pauseSeconds,procedureStart=-1,procedureEnd=-1;
        bool pauseLatched,resumeBlocked;
        Pose[] pausedPoses=new Pose[6];
        Transform[] pausedTools=Array.Empty<Transform>();
        bool[] pausedKinematic=new bool[6],pausedGravity=new bool[6];
        bool previousAllow=true;
        bool ownsSettings;
        bool ownsDisplayRate;
        float previousDisplayRate;
        CuttableTissue previousExclusive;
        Func<CuttableTissue,bool> previousTargetFilter;
        DclPenaltyProfile penaltySettings;
        bool ownsPenaltySettings;
        Pose scalpelHome;
        Action<string,string> toolLogger;
        string T(string key)=>DclText.Get(key,language);

        IEnumerator Start()
        {
            yield return null;
            try{Initialize();}
            catch(Exception e){Breathing?.Dispose();Retraction?.Dispose();Ready=false;SetupError=e.Message;Debug.LogError("DCL setup failed: "+e,this);Tools?.Dispose();GetComponent<DclSceneEquipment>()?.Dispose();Access?.Restore(true);if(root)Destroy(root);if(cuttingSystem&&ownsSettings){cuttingSystem.allowCutting=previousAllow;cuttingSystem.exclusiveTarget=previousExclusive;cuttingSystem.targetFilter=previousTargetFilter;cuttingSystem.maximumGrowthFactor=oldGrowth;}RestoreDisplayRate();enabled=false;}
        }
        public void Initialize()
        {
            if(Ready)return;
            if(!cuttingSystem)cuttingSystem=GetComponent<SurgeryCuttingSystem>();
            if(!scalpel)scalpel=FindAnyObjectByType<ScalpelCutter>();
            if(!playerMovement)playerMovement=FindAnyObjectByType<DclPlayerMovement>();
            if(!cuttingSystem||!cuttingSystem.humanModel||!scalpel)throw new InvalidOperationException("Assign the cutting system, patient and scalpel.");
            if(!profile)profile=Resources.Load<DclScenarioProfile>("Dcl/Default Scenario");
            if(!profile)throw new InvalidOperationException("Missing Resources/Dcl/Default Scenario.");
            if(OVRManager.instance&&OVRManager.display!=null)
            {var available=OVRManager.display.displayFrequenciesAvailable;if(available!=null&&Array.IndexOf(available,profile.preferredRefreshRate)>=0){previousDisplayRate=OVRManager.display.displayFrequency;OVRManager.display.displayFrequency=profile.preferredRefreshRate;ownsDisplayRate=true;}}
            previousAllow=cuttingSystem.allowCutting;previousExclusive=cuttingSystem.exclusiveTarget;previousTargetFilter=cuttingSystem.targetFilter;oldGrowth=cuttingSystem.maximumGrowthFactor;
            ownsSettings=true;
            cuttingSystem.allowCutting=false;cuttingSystem.maximumGrowthFactor=Mathf.Max(6,oldGrowth);
            art=new DclArt(profile.assistantGloveMaterial,profile.assistantHandOpacity);root=new GameObject("DCL Session");root.transform.SetParent(cuttingSystem.humanModel,true);
            Access=new AbdominalAccessController(art,profile);Access.Build(cuttingSystem.humanModel,cuttingSystem,root.transform);
            cuttingSystem.exclusiveTarget=Access.Skin;
            Evaluator=new MidlineIncisionEvaluator(profile,Access.Reference);Access.Skin.CutCommitted+=OnCut;
            Reservoir=new CavityBloodReservoir(Access,art,profile);Tools=new DclTools(Access,Reservoir,art,profile,GetComponent<DclSceneEquipment>());
            EnsureControllerGrab(scalpel.gameObject,scalpel.grabbable);
            scalpelHome=new Pose(scalpel.transform.position,scalpel.transform.rotation);
            Recorder=new DclSessionRecorder();toolLogger=(action,target)=>Recorder.Log(Phase,action,target);
            if(profile.includeHemorrhageControl)
            {
                Trauma=new DclHemorrhageProcedure(this,art);
            }
            BuildPauseTargets();
            penaltySettings=profile.penaltyProfile?profile.penaltyProfile:Resources.Load<DclPenaltyProfile>("Dcl/Default Penalties");
            if(!penaltySettings){penaltySettings=ScriptableObject.CreateInstance<DclPenaltyProfile>();ownsPenaltySettings=true;}
            Penalties=new DclPenaltyMonitor(this,penaltySettings);Injuries=new DclInjurySystem(this,art,penaltySettings);
            if(Trauma!=null)Assessment=new DclAssessmentProcedure(this);
            Retraction=new DclContactRetraction(this);
            Breathing=new DclPatientBreathing(this);
            cuttingSystem.targetFilter=AllowedTissue;
            visualGuidance=new DclGuidance(this,art);
            foreach(var view in FindObjectsByType<DclProcedureUi>(FindObjectsInactive.Include))if(view.gameObject.scene==gameObject.scene){ui=view;break;}
            if(!ui)throw new InvalidOperationException("Place the authored Assets/UI/Dcl/Prefabs/DCL UI.prefab in the scene.");
            ui.gameObject.SetActive(true);ui.Bind(this);
            Ready=true;BeginAttempt();
        }
        static void EnsureControllerGrab(GameObject go,Grabbable grabbable)
        {
            if(!grabbable||go.GetComponentInChildren<GrabInteractable>(true))return;
            var body=go.GetComponent<Rigidbody>();if(!body)return;
            var child=new GameObject("Controller grab support");child.SetActive(false);child.transform.SetParent(go.transform,false);
            var grab=child.AddComponent<GrabInteractable>();grab.InjectRigidbody(body);grab.InjectOptionalPointableElement(grabbable);grab.UseClosestPointAsGrabSource=true;child.SetActive(true);
        }
        void OnCut(CuttableTissue tissue,System.Collections.Generic.IReadOnlyList<CutSurface> surfaces)
        {
            if(Phase!=DclPhase.Incision||Paused||Stopped)return;
            int firstNew=Evaluator.Trace.Count;Evaluator.Record(tissue,surfaces,Access.Frame);Penalties?.RecordIncision(Evaluator.Trace,firstNew);Recorder.Log(Phase,"committed_skin_cut",tissue.name,Evaluator.Coverage.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture));
        }
        bool AllowedTissue(CuttableTissue tissue)
        {
            if(!ClinicalActive)return false;
            if(previousTargetFilter!=null&&!previousTargetFilter(tissue))return false;
            if(Phase==DclPhase.Incision)return tissue==Access.Skin;
            if(Access.Opening<0.99f||Trauma!=null&&Trauma.Anatomy.Moving||!Injuries.IsRegistered(tissue)||!scalpel.bladeTip)return false;
            var p=Access.Frame.InverseTransformPoint(scalpel.bladeTip.position);
            return Mathf.Abs(p.x)<=Access.OpenHalfWidth&&Mathf.Abs(p.z)<=Access.HalfLength&&p.y<=Access.Height(p.x,p.z)+0.01f;
        }
        public void BeginAttempt()
        {
            if(!Ready)return;
            if(AnyToolHeld){restartPending=true;hintKey="release";return;}
            if(pauseLatched)RestorePausedTools();
            restartPending=false;Breathing?.Reset();Retraction?.Reset();cuttingSystem.allowCutting=false;cuttingSystem.ResetSession();cuttingSystem.exclusiveTarget=Access.Skin;
            Stopped=false;StopReason=StopTarget=null;Penalties?.Reset();Injuries?.Reset();Trauma?.Reset();Access.ReapplyMask();Access.SetExposureWidth(profile.openingHalfWidth);Access.SetOpening(0);Evaluator.Reset();Reservoir.Reset();Tools.Reset();DclArt.ResetBody(scalpel.transform,scalpelHome);
            IncisionSeconds=EvacuationSeconds=AspirationSeconds=openingTime=completionTime=pauseSeconds=liquidVisualTime=0;procedureStart=procedureEnd=-1;hintLevel=0;hintKey=null;hintUntil=0;manualPause=false;Phase=DclPhase.Briefing;
            Assessment?.Reset();RefreshAssistantVisibility();BeginRecording();Recorder.Log(Phase,"attempt_started");
            ui?.ResetReview();ui?.Refresh();
        }
        void BeginRecording()
        {
            Penalties?.Reset();Recorder.Begin(profile,mode,language);Recorder.Report.assisted=guidance||openingLabels||openingDemonstration;
            Recorder.Report.fourPhase=FourPhase;
            Recorder.Log(Phase,"assistance_initial",value:$"guidance={guidance};opening_labels={openingLabels};demonstration={openingDemonstration}");
        }
        public void StartProcedure()
        {if(Ready&&Phase==DclPhase.Briefing&&!Paused&&!Stopped){procedureStart=Time.realtimeSinceStartup;Phase=DclPhase.Incision;Reservoir.SetVisible(true);playerMovement?.TeleportToSimulation();Recorder.Log(Phase,"phase_started");}}
        public void ReturnPlayerToSpawn(){if(playerMovement)playerMovement.TeleportToSpawn();}
        void FinishProcedure(){procedureEnd=Time.realtimeSinceStartup;Phase=DclPhase.Debrief;}
        public void SetInterfaceLock(bool locked){interfaceLocked=locked;if(Ready)UpdatePauseState();}
        void Update()
        {
            if(!Ready)return;
            bool wasTracking=tracking;tracking=Application.isEditor||HeadTracked();
            if(wasTracking!=tracking)Recorder.Log(Phase,tracking?"tracking_restored":"tracking_lost");
            UpdatePauseState();
            if(restartPending&&!AnyToolHeld)BeginAttempt();
            float dt=Time.unscaledDeltaTime;
            if(Paused&&!Stopped&&Phase!=DclPhase.Briefing&&Phase!=DclPhase.Debrief)pauseSeconds+=dt;
            if(dt>0.25f){if(Phase==DclPhase.Evacuation||Phase==DclPhase.Packing||Phase==DclPhase.Pringle)Recorder.Log(Phase,"system_stall","",dt.ToString("0.000"));dt=0;}
            if(Paused||restartPending||Stopped||Phase==DclPhase.Briefing||Phase==DclPhase.Debrief)dt=0;
            if(mode==DclMode.Assessment)guidance=openingLabels=openingDemonstration=false;
            if(FreeAssessment&&dt>0)Phase=Assessment.ActivePhase;
            if(Phase==DclPhase.Incision)IncisionSeconds+=dt;
            bool operative=Phase==DclPhase.Evacuation||Phase==DclPhase.Packing||Phase==DclPhase.Pringle;
            cuttingSystem.exclusiveTarget=operative?null:Access.Skin;
            cuttingSystem.allowCutting=(Phase==DclPhase.Incision||operative)&&dt>0;
            if(dt>0)Injuries.PrepareBladeTargets();
            if(Phase==DclPhase.Incision&&dt>0&&Evaluator.Complete)
            {
                CaptureIncision();Phase=DclPhase.AssistedOpening;cuttingSystem.allowCutting=false;cuttingSystem.EndStroke();Access.Skin.ResetForAttempt();Access.SetOpening(0.0001f);Recorder.Log(Phase,"incision_complete");
            }
            if(Phase==DclPhase.AssistedOpening&&dt>0)
            {
                bool bladeClear=!scalpel.bladeTip||!InOpening(scalpel.bladeTip.position,0.06f);
                if(!bladeClear)IncisionSeconds+=dt;
                if(bladeClear)
                {
                    openingTime+=dt;float duration=openingDemonstration?profile.openingSeconds:0.65f;Access.SetOpening(Mathf.SmoothStep(0,1,openingTime/Mathf.Max(0.1f,duration)));
                    if(openingTime>=duration){Access.SetOpening(1);Phase=DclPhase.Evacuation;Reservoir.SetVisible(true);Tools.ShowClots(true);if(mode==DclMode.Assessment)Assessment?.Open();Recorder.Log(Phase,"phase_started");}
                }
            }
            bool evacuating=(Phase==DclPhase.Evacuation||FreeAssessment&&!Recorder.Report.evacuationComplete)&&dt>0&&!restartPending;
            bool active=(Phase==DclPhase.Evacuation||Phase==DclPhase.Packing||Phase==DclPhase.Pringle)&&dt>0&&!restartPending;
            float removed=Tools.Tick(active,dt,profile,toolLogger);
            Trauma?.Tick(dt);
            Breathing?.Tick(!Paused&&!restartPending&&!Stopped&&Phase!=DclPhase.Briefing&&Phase!=DclPhase.Debrief?Time.unscaledDeltaTime:0);
            Retraction?.Tick(dt);
            if(Stopped)dt=0;
            Injuries.Tick(operative?dt:0);Penalties.Tick(dt);
            if(evacuating&&!Stopped)
            {
                if(Phase==DclPhase.Evacuation)EvacuationSeconds+=dt;if(removed>0)AspirationSeconds+=dt;
                if(Tools.State==SuctionState.Obstructed){protectedSeconds+=dt;if(protectedSeconds>1){Recorder.Log(Phase,"tip_obstructed");protectedSeconds=0;}}else protectedSeconds=0;
                bool complete=profile.DrainageTargetMet(Reservoir.RemainingFraction)&&(!profile.requireEvacuationVisibility||Reservoir.MinimumVisibility>=profile.requiredVisibility)&&Tools.DisposedCount==4&&(Trauma!=null||!AnyToolHeld&&!cuttingSystem.HasPendingWork);
                completionTime=complete?completionTime+dt:0;
                if(completionTime>=profile.completionHold&&!Recorder.Report.evacuationComplete)CompleteEvacuation();
            }
            if(Trauma!=null&&dt>0&&!FreeAssessment)
            {
                if(Phase==DclPhase.Packing&&Trauma.Packing.Complete)
                {Trauma.CapturePacking(Recorder.Report);Phase=DclPhase.Pringle;Trauma.BeginPringle();SaveReport();}
                if(Phase==DclPhase.Pringle&&Trauma.Complete)
                {Trauma.CaptureCompletion(Recorder.Report);FinishProcedure();Recorder.Report.complete=true;Recorder.Report.combinedScore=(Recorder.Report.incisionScore+Recorder.Report.evacuationScore+Recorder.Report.packingScore+Recorder.Report.pringleScore)*0.25f;Recorder.Log(Phase,"segment_complete");SaveReport();}
            }
            RefreshAssistantVisibility();Access.UpdateMask();
            liquidVisualTime+=(active||Phase==DclPhase.Incision||Phase==DclPhase.AssistedOpening)?dt:0;
            if(Time.unscaledTime>=nextVisualUpdate){Reservoir.Tick(liquidVisualTime);liquidVisualTime=0;visualGuidance.Tick();nextVisualUpdate=Time.unscaledTime+1f/30;}
            ui.Tick();
        }
        void LateUpdate(){Retraction?.LateTick();}
        public void StopSimulation(string reason,string incident="",string target="")
        {
            if(!Ready||Stopped||Phase==DclPhase.Briefing||Phase==DclPhase.Debrief)return;
            Stopped=true;StopReason=reason;StopTarget=target;
            procedureEnd=Time.realtimeSinceStartup;
            var r=Recorder.Report;r.complete=false;r.stopped=true;r.stoppedPhase=Phase.ToString();r.stopReason=reason;r.stopIncident=incident;r.stopTarget=target;r.stoppedAt=Penalties.ActiveSeconds;
            Retraction?.Suspend();cuttingSystem.allowCutting=false;cuttingSystem.SuspendPendingCuts();Tools.Suspend();Injuries.Tick(0);Trauma?.Tick(0);UpdatePauseState();
            Recorder.Log(Phase,"simulation_stopped",target,reason);SaveReport();ReturnPlayerToSpawn();ui?.Refresh();
        }
        static bool HeadTracked()
        {var head=InputDevices.GetDeviceAtXRNode(XRNode.Head);return head.isValid&&(!head.TryGetFeatureValue(CommonUsages.isTracked,out var tracked)||tracked);}
        void BuildPauseTargets()
        {
            var targets=new System.Collections.Generic.List<Transform>{scalpel.transform};foreach(var item in Tools.Items)targets.Add(item.transform);
            if(Trauma!=null){foreach(var pad in Trauma.Packing.Pads)targets.Add(pad.transform);targets.Add(Trauma.Tool.Applier.transform);targets.Add(Trauma.Tool.Clamp.transform);}
            pausedTools=targets.ToArray();pausedPoses=new Pose[pausedTools.Length];pausedKinematic=new bool[pausedTools.Length];pausedGravity=new bool[pausedTools.Length];
        }
        static int ToolDepth(Transform t){int depth=0;while(t.parent){depth++;t=t.parent;}return depth;}
        Transform PausedTool(int index)=>pausedTools[index];
        void UpdatePauseState()
        {
            bool requested=manualPause||!focused||!tracking||Stopped||InterfaceLocked;
            if(requested)Retraction?.Suspend();
            if(requested&&!pauseLatched)
            {
                pauseLatched=true;
                cuttingSystem.SuspendPendingCuts();
                // Disposal can reparent clots after initialization; always restore parents first.
                Array.Sort(pausedTools,(a,b)=>ToolDepth(a).CompareTo(ToolDepth(b)));
                for(int i=0;i<pausedPoses.Length;i++)
                {var t=PausedTool(i);pausedPoses[i]=new Pose(t.position,t.rotation);var body=t.GetComponent<Rigidbody>();if(!body)continue;bool held=t==scalpel.transform?scalpel.IsHeld:t.GetComponent<DclGrabItem>().IsHeld;pausedKinematic[i]=!held&&body.isKinematic;pausedGravity[i]=body.useGravity;if(!held)body.isKinematic=true;}
            }
            resumeBlocked=pauseLatched&&!requested&&AnyToolHeld;
            if(pauseLatched&&!requested&&!resumeBlocked)
            {
                RestorePausedTools();Recorder.Log(Phase,"pause_tool_poses_restored");
            }
        }
        void RestorePausedTools()
        {
            for(int i=0;i<pausedPoses.Length;i++)
            {var t=PausedTool(i);DclArt.ResetBody(t,pausedPoses[i]);var body=t.GetComponent<Rigidbody>();if(body){body.isKinematic=pausedKinematic[i];body.useGravity=pausedGravity[i];if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}}}
            pauseLatched=resumeBlocked=false;
            Tools?.ResetInteractionEdges();Trauma?.Packing.ResetInteractionEdges();
            Tools?.Equipment?.ResetHoses();
        }
        bool InOpening(Vector3 point,float height)
        {var p=Access.Frame.InverseTransformPoint(point);return Mathf.Abs(p.x)<Access.HalfWidth&&Mathf.Abs(p.z)<Access.HalfLength&&Mathf.Abs(p.y-Access.Height(p.x,p.z))<height;}
        void CaptureIncision()
        {var r=Recorder.Report;r.incisionScore=Evaluator.Score;r.coverage=Evaluator.Coverage;r.deviationMm=Evaluator.MeanDeviation*1000;r.precision=Evaluator.Precision;r.framePosition=Access.Frame.position;r.frameRotation=Access.Frame.rotation;r.referenceCurve=(Vector3[])Evaluator.Reference.Clone();r.incisionTrace=new Vector3[Evaluator.Trace.Count];for(int i=0;i<r.incisionTrace.Length;i++)r.incisionTrace[i]=Evaluator.Trace[i];}
        void CompleteEvacuation()
        {
            var r=Recorder.Report;r.evacuationComplete=true;r.evacuationSeconds=EvacuationSeconds;r.aspirationSeconds=AspirationSeconds;r.removedFraction=1-Reservoir.RemainingFraction;r.disposedClots=Tools.DisposedCount;
            r.evacuationScore=profile.TimeScore(EvacuationSeconds);
            if(FreeAssessment){Recorder.Log(Phase,"evacuation_complete");}
            else if(Trauma!=null){Phase=DclPhase.Packing;Trauma.BeginPacking();Recorder.Log(Phase,"evacuation_complete");}
            else{FinishProcedure();r.complete=true;r.combinedScore=(r.incisionScore+r.evacuationScore)*0.5f;Recorder.Log(Phase,"segment_complete");}SaveReport();
        }
        public void SaveReport()
        {try{if(Ready&&Access.Frame){CaptureIncision();var r=Recorder.Report;if(!r.evacuationComplete){r.evacuationSeconds=EvacuationSeconds;r.aspirationSeconds=AspirationSeconds;r.removedFraction=1-Reservoir.RemainingFraction;r.disposedClots=Tools.DisposedCount;}Trauma?.Capture(r);Penalties?.Capture(r);Assessment?.Capture(r);r.phaseActiveSeconds=new[]{IncisionSeconds,EvacuationSeconds,Trauma?.PackingSeconds??0,Trauma?.PringleSeconds??0};r.playerActiveSeconds=PlayerSeconds;r.assistedAccessSeconds=openingTime+(Trauma?.AccessSeconds??0);r.pauseSeconds=pauseSeconds;r.procedureWallSeconds=procedureStart<0?0:(procedureEnd>=0?procedureEnd:Time.realtimeSinceStartup)-procedureStart;}LastReportPath=Recorder.Save();}catch(Exception e){Debug.LogWarning("DCL could not save session report: "+e.Message,this);}}
        public void RefreshPresentation(){if(!Ready)return;RefreshAssistantVisibility();Reservoir.Tick(0);visualGuidance.Tick();ui.Refresh();}
        void RefreshAssistantVisibility()
        {
            bool show=Phase!=DclPhase.Packing;
            if(Access?.OpeningAssistance!=null)foreach(var hand in Access.OpeningAssistance.Hands)if(hand)hand.gameObject.SetActive(show);
            Trauma?.Anatomy.SetAssistantVisible(show);
        }
        public void FinishAssessment()
        {
            if(!FreeAssessment||!ClinicalActive)return;
            if(!Recorder.Report.evacuationComplete&&profile.DrainageTargetMet(Reservoir.RemainingFraction)&&(!profile.requireEvacuationVisibility||Reservoir.MinimumVisibility>=profile.requiredVisibility)&&Tools.DisposedCount==4)CompleteEvacuation();
            Penalties.ConfirmStage();Recorder.Report.submitted=true;Recorder.Report.complete=true;
            Recorder.Log(Phase,"assessment_submitted");cuttingSystem.allowCutting=false;cuttingSystem.SuspendPendingCuts();
            FinishProcedure();SaveReport();ui?.Tick();
        }
        public void HandleAction(int action)
        {
            if(!Ready)return;
            if(mode==DclMode.Assessment&&(action==2||action==4||action==5||action==7))return;
            switch(action)
            {
                case 0:if(Phase==DclPhase.Debrief||Stopped)BeginAttempt();else StartProcedure();break;
                case 1:if(Phase==DclPhase.Briefing){mode=mode==DclMode.Training?DclMode.Assessment:DclMode.Training;guidance=openingLabels=openingDemonstration=mode==DclMode.Training;BeginRecording();}break;
                case 2:guidance=!guidance;if(guidance&&mode==DclMode.Assessment)Recorder.Hint(Phase,"guidance_level_3");Recorder.Log(Phase,"guidance",value:guidance.ToString());break;
                case 3:language=language==DclLanguage.Indonesian?DclLanguage.English:DclLanguage.Indonesian;Recorder.Log(Phase,"language",value:language.ToString());Recorder.Report.language=language.ToString();break;
                case 4:openingLabels=!openingLabels;if(openingLabels&&mode==DclMode.Assessment)Recorder.Hint(Phase,"opening_labels");Recorder.Log(Phase,"opening_labels",value:openingLabels.ToString());break;
                case 5:openingDemonstration=!openingDemonstration;if(openingDemonstration&&mode==DclMode.Assessment)Recorder.Hint(Phase,"opening_demonstration");Recorder.Log(Phase,"opening_demonstration",value:openingDemonstration.ToString());break;
                case 6:manualPause=!manualPause;if(manualPause)Retraction?.Suspend();Recorder.Log(Phase,manualPause?"manual_pause":"manual_resume");break;
                case 7:hintLevel=Mathf.Min(3,hintLevel+1);hintKey=hintLevel==1?"hint1":Phase==DclPhase.Incision?"hint2cut":Phase==DclPhase.Packing?"hint2pack":Phase==DclPhase.Pringle?"hint2pringle":"hint2clean";hintUntil=Time.unscaledTime+8;Recorder.Hint(Phase,"level_"+hintLevel);if(hintLevel==3)guidance=true;break;
                case 8:CaptureIncision();Recorder.Log(Phase,"restart_requested");SaveReport();BeginAttempt();break;
                case 9:if(!Stopped){Tools.Recover();Trauma?.Recover();if(!scalpel.IsHeld)DclArt.ResetBody(scalpel.transform,scalpelHome);Recorder.Log(Phase,"tools_recovered");}break;
                case 10:if(!Stopped)Trauma?.Tool.ToggleHandLever();break;
                case 11:Penalties.ConfirmStage();SaveReport();break;
                case 12:ui.TogglePenalties();break;
                case 13:ui.PenaltyPage(1);break;
                case 14:ui.PenaltyPage(-1);break;
                case 15:ui.ClosePenaltyDetail();break;
                case 16:FinishAssessment();break;
                default:if(action>=100&&action<105)ui.OpenPenaltyDetail(action-100);break;
            }
            ui.Refresh();
        }
        public string StopExplanation
        {
            get
            {
                string cause="";
                if(Recorder?.Report!=null)foreach(var incident in Recorder.Report.penaltyIncidents)
                    if(incident.id==Recorder.Report.stopIncident){cause=DclPenaltyText.Name(incident.rule,language)+"\n";break;}
                return cause+T(StopReason)+"\n"+DclText.Entity(StopTarget,language);
            }
        }
        public string Objective
        {
            get
            {
                if(Stopped)return T("stopped_warning")+"\n"+StopExplanation;
                if(restartPending)return T("release");
                if(resumeBlocked)return T("release");
                if(Phase==DclPhase.Briefing)return T(FourPhase?"brief4":"brief");if(Phase==DclPhase.Incision)return T("cut");
                if(Phase==DclPhase.AssistedOpening){if(scalpel.bladeTip&&InOpening(scalpel.bladeTip.position,0.06f))return T("clear_blade");return openingLabels?T(openingTime<profile.openingSeconds*0.28f?"deep":"retract")+"\n"+T("layers"):T("opening");}
                if(Phase==DclPhase.Packing)return T("pack_objective");if(Phase==DclPhase.Pringle)return T(Trauma.ObjectiveKey);
                return T(Phase==DclPhase.Evacuation?"clean":FourPhase?"temporary_control":"done");
            }
        }
        public string Measures
        {
            get
            {
                if(!Ready)return "";
                if(Stopped)
                {
                    var r=Recorder.Report;
                    return $"{T("score1")}: {r.incisionScore:0.0}/100\n{T("score2")}: "+(r.evacuationComplete?$"{r.evacuationScore:0.0}/100":T("unfinished"))+"\n"+(FourPhase?T("score3")+": "+(r.packingComplete?$"{r.packingScore:0.0}/100":T("unfinished"))+"\n"+T("score4")+": "+(r.pringleComplete?$"{r.pringleScore:0.0}/100":T("unfinished")):"");
                }
                if(Phase==DclPhase.Incision&&guidance)return $"{T("coverage")}: {Evaluator.Coverage:P0}\n{T("deviation")}: {Evaluator.MeanDeviation*1000:0.0} mm\n{T("gap")}: {Evaluator.LongestGap*1000:0} mm";
                if(Phase==DclPhase.Evacuation)return guidance?$"{T("drained")}: {1-Reservoir.RemainingFraction:P0} / {profile.requiredDrainFraction:P0}   {T("clots")}: {Tools.DisposedCount}/4\n{T("time")}: {EvacuationSeconds:0.0} s":$"{T("time")}: {EvacuationSeconds:0.0} s";
                if(Phase==DclPhase.Packing)return guidance?$"{T("ruq")}: {Trauma.Packing.Counts[0]}/{profile.padsPerQuadrant}   {T("luq")}: {Trauma.Packing.Counts[1]}/{profile.padsPerQuadrant}\n{T("rlq")}: {Trauma.Packing.Counts[2]}/{profile.padsPerQuadrant}   {T("llq")}: {Trauma.Packing.Counts[3]}/{profile.padsPerQuadrant}\n{T("task_time")}: {Trauma.PackingSeconds:0.0} s":$"{T("task_time")}: {Trauma.PackingSeconds:0.0} s";
                if(Phase==DclPhase.Pringle&&Trauma.Step==DclPringleStep.ResidualEvacuation)return $"{T("residual_drained")}: {Trauma.ResidualDrainFraction:P0} / {DclHemorrhageProcedure.ResidualDrainTarget:P0}\n{T("task_time")}: {Trauma.PringleSeconds:0.0} s";
                if(Phase==DclPhase.Pringle)return $"{T("task_time")}: {Trauma.PringleSeconds:0.0} s\n{T("occlusion")}: {Trauma.Tool.OcclusionSeconds:0.0} s\n{T("control_state")}: {T(Trauma.Tool.Closed?"inflow_restricted":Trauma.Packing.CompressionEffective?"packing_control":"inflow_active")}";
                if(Phase==DclPhase.Debrief){var r=Recorder.Report;return $"{T("score1")}: {r.incisionScore:0.0}/100\n{T("score2")}: {r.evacuationScore:0.0}/100\n"+(FourPhase?$"{T("score3")}: {r.packingScore:0.0}/100\n{T("score4")}: {r.pringleScore:0.0}/100\n":"")+$"{T("total")}: {r.combinedScore:0.0}/100\n{T(r.assisted?"assisted":"independent")} • {r.hints}";}
                return T(mode==DclMode.Training?"practice":"assessment");
            }
        }
        public string Status
        {
            get {
                if(Stopped)return T("stopped_status");
                if(Paused)return T(manualPause?"paused":"tracking");
                if(Phase==DclPhase.Incision&&Access!=null&&Access.Skin&&Access.Skin.LastCutResult==CutResult.GeometryLimit)
                    return language==DclLanguage.Indonesian?"Batas mesh tercapai. Ulangi percobaan; hindari menggores area yang sama berulang kali.":"Mesh limit reached. Restart the attempt; avoid repeatedly cutting the same area.";
                if(Penalties!=null&&Penalties.OcclusionWarning)return T("occlusion_warning");
                if(Penalties!=null&&Penalties.LastRule!=null&&Penalties.ActiveSeconds<Penalties.WarningUntil)return mode==DclMode.Training?DclPenaltyText.Name(Penalties.LastRule,language)+" • "+DclText.Entity(Penalties.LastTarget,language):T("safety_event");
                if(mode==DclMode.Assessment)return T("assessment_active");
                if(hintKey!=null&&Time.unscaledTime<hintUntil)return T(hintKey);
                if(Phase==DclPhase.Packing)return T(Trauma.StatusKey);
                if(Phase==DclPhase.Pringle&&Trauma.Step==DclPringleStep.ResidualEvacuation)return T(Tools.State==SuctionState.Fluid?"fluid":Tools.State==SuctionState.Obstructed?"blocked":"residual_suction");
                if(Phase==DclPhase.Pringle)return T(Trauma.Step==DclPringleStep.LoadAndApply?Trauma.Tool.Feedback:Trauma.StatusKey);
                if(Phase==DclPhase.Evacuation)return T(Tools.State==SuctionState.Fluid?"fluid":Tools.State==SuctionState.Obstructed?"blocked":Tools.State==SuctionState.Air?"air":"idle");
                if(Phase==DclPhase.Debrief)return T(FourPhase?"temporary_control":"done");
                return "";
            }
        }
        void OnApplicationFocus(bool value)
        {
#if UNITY_EDITOR
            focused=Application.isBatchMode||bypassUiForChecks||value;
#else
            focused=value;
#endif
            if(Ready)Recorder.Log(Phase,value?"focus_restored":"focus_lost");
        }
        void OnApplicationPause(bool value)
        {
#if UNITY_EDITOR
            focused=bypassUiForChecks||!value;
#else
            focused=!value;
#endif
            if(Ready){Recorder.Log(Phase,value?"app_paused":"app_resumed");if(value)SaveReport();}
        }
        void OnDisable()
        {if(!Ready)return;Breathing?.Suspend();Retraction?.Suspend();Recorder.Log(Phase,"scenario_disabled");if(ui)ui.Suspend();Tools.Suspend();Tools.Equipment?.SetVisible(false);Injuries?.Suspend();Trauma?.Suspend();Access.Restore();if(root)root.SetActive(false);if(cuttingSystem){cuttingSystem.allowCutting=false;cuttingSystem.SuspendPendingCuts();cuttingSystem.exclusiveTarget=previousExclusive;}}
        void OnEnable()
        {if(!Ready)return;if(root)root.SetActive(true);Tools.Equipment?.SetVisible(true);if(ui)ui.Resume();Access.ReapplyMask();Breathing?.Resume();Trauma?.Resume();Injuries?.Resume();cuttingSystem.exclusiveTarget=Access.Skin;Recorder.Log(Phase,"scenario_enabled");}
        void OnDestroy()
        {
            if(Ready&&Recorder?.Report!=null)SaveReport();
            if(Access?.Skin)Access.Skin.CutCommitted-=OnCut;
            Breathing?.Dispose();Retraction?.Dispose();Assessment?.Dispose();Penalties?.Dispose();Injuries?.Dispose();Trauma?.Dispose();Reservoir?.Dispose();Access?.Restore(true);Tools?.Dispose();ui?.Dispose();
            if(cuttingSystem&&ownsSettings){cuttingSystem.allowCutting=previousAllow;cuttingSystem.exclusiveTarget=previousExclusive;cuttingSystem.targetFilter=previousTargetFilter;cuttingSystem.maximumGrowthFactor=oldGrowth;}
            if(ownsPenaltySettings&&penaltySettings)Destroy(penaltySettings);
            RestoreDisplayRate();
            if(root)Destroy(root);art?.Dispose();
        }
        void RestoreDisplayRate()
        {if(ownsDisplayRate&&OVRManager.instance&&OVRManager.display!=null)OVRManager.display.displayFrequency=previousDisplayRate;ownsDisplayRate=false;}
    }
}
