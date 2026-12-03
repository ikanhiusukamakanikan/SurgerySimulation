using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace Surgery
{
    public enum DclUiScreen {MainMenu,Learning,Quiz,QuizResult,Patient,Settings,Clinical,Results}
    // Presenter for saved prefab objects. No layout, sprite or control is created at runtime.
    [DisallowMultipleComponent]
    public sealed class DclProcedureUi : MonoBehaviour
    {
        public Canvas canvas;
        public GameObject[] screens;
        public GameObject reminder,stopWarning,homeConfirm;
        public DclLearningBook learningBook;
        public DclQuizBank quizBank;
        public DclUiAudio audioSettings;
        public TMP_Text bookTitle,bookBody,bookProgress;
        public Image bookImage;
        public DclUiAction bookBack,bookNext;
        public TMP_Text quizPrompt,quizProgress,quizSummary,quizExplanation;
        public Image quizImage;
        public DclUiAction[] answerButtons;
        public DclUiAction quizBack,quizNext,quizSubmit;
        public TMP_Text patientIdentity,patientBackground,patientContext;
        public TMP_Text[] patientVitals;
        public TMP_Text reminderText,stopText;
        public TMP_Text clinicalTitle,clinicalObjective,clinicalMetrics,clinicalStatus;
        public GameObject clinicalGuidance;
        public DclUiAction[] practiceControls;
        public DclUiAction finishProcedure;
        public TMP_Text resultScore,resultState,timeValue,timeFeedback,safetyValue,safetyFeedback;
        public GameObject[] resultPages,topRows;
        public DclUiAction[] resultTabs;
        public Image[] topFills;
        public TMP_Text[] topNames,topValues;
        public TMP_Text penaltyEmpty,penaltyPage,penaltyDetail,recommendationText,additionalText;
        public DclUiAction[] analysisRows;
        public TMP_Text[] analysisLabels;
        public DclUiAction categoryPrevious,categoryNext,detailPrevious,detailNext;
        [Header("Editable prototype feedback targets, active seconds")]
        public float withinTargetSeconds=480,reviewTargetSeconds=720;
        public Color selectedColor=new Color(0.06f,0.47f,0.73f),normalColor=new Color(0.085f,0.078f,0.078f);
        public Color listRowColor=new Color(0.16f,0.15f,0.14f);
        public DclUiScreen Screen {get;private set;}
        public DclScenarioController Scenario {get;private set;}
        public DclQuizAttempt Quiz {get;private set;}
        public int LearningIndex {get;private set;}
        public int ResultTab {get;private set;}
        public bool ExitRequested {get;private set;}
        public bool CanStart=>Screen==DclUiScreen.Patient;
        public bool AllowsPlayerMovement=>isActiveAndEnabled&&Screen==DclUiScreen.Clinical&&Scenario&&Scenario.ClinicalActive
            &&!reminder.activeSelf&&!homeConfirm.activeSelf&&!stopWarning.activeSelf;
        DclUiLabel[] localized;
        DclMode destination;
        bool quizFromMode,previousPause,pendingReset;
        int quizReviewIndex,categoryPage,detailPage;
        string selectedRule,observedStopSession;
        DclPhase observedPhase=DclPhase.Briefing;
        float nextRefresh;
        DclLanguage appliedLanguage=(DclLanguage)(-1);
        DclLanguage Language=>Scenario?Scenario.language:DclLanguage.Indonesian;
        bool Id=>Language==DclLanguage.Indonesian;
        string L(string id,string en)=>Id?id:en;
        void Awake()
        {
            localized=GetComponentsInChildren<DclUiLabel>(true);
            if(canvas){canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=Camera.main;}
            Show(DclUiScreen.MainMenu);
        }
        public void Bind(DclScenarioController owner)
        {
            Scenario=owner;ResetReview();
            if(Application.isPlaying)
            {
                var soundPlayer=owner.GetComponent<DclScenarioAudio>();
                if(!soundPlayer)soundPlayer=owner.gameObject.AddComponent<DclScenarioAudio>();
                soundPlayer.Bind(owner);
            }
            Refresh();
        }
        public void ResetReview(){ClearQuiz();LearningIndex=ResultTab=categoryPage=detailPage=0;selectedRule=null;observedPhase=DclPhase.Briefing;observedStopSession=null;Show(DclUiScreen.MainMenu);}
        public void Tick()
        {
            if(!Scenario)return;
            if(pendingReset&&Scenario.Ready&&!Scenario.AnyInstrumentHeld){pendingReset=false;BeginPatient();}
            if(Scenario.Stopped&&observedStopSession!=Scenario.Recorder.Report.sessionId)
            {observedStopSession=Scenario.Recorder.Report.sessionId;stopWarning.SetActive(true);stopText.text=Scenario.Objective;}
            if(Scenario.Phase==DclPhase.Debrief&&observedPhase!=DclPhase.Debrief)ShowResults();
#if UNITY_EDITOR
            if(Scenario.bypassUiForChecks&&Scenario.Phase!=DclPhase.Briefing&&Scenario.Phase!=DclPhase.Debrief&&Screen!=DclUiScreen.Results&&Screen!=DclUiScreen.Clinical&&!Scenario.Stopped)Show(DclUiScreen.Clinical);
#endif
            observedPhase=Scenario.Phase;
            if(Time.unscaledTime>=nextRefresh){Refresh();nextRefresh=Time.unscaledTime+0.15f;}
        }
        public void Show(DclUiScreen value)
        {
            Screen=value;for(int i=0;i<screens.Length;i++)if(screens[i])screens[i].SetActive(i==(int)value);
            audioSettings?.SetClinical(value==DclUiScreen.Clinical);
            if(reminder)reminder.SetActive(false);if(stopWarning)stopWarning.SetActive(false);if(homeConfirm)homeConfirm.SetActive(false);
            if(Scenario){if(value!=DclUiScreen.Clinical&&Scenario.Stopped)observedStopSession=Scenario.Recorder.Report.sessionId;Scenario.SetInterfaceLock(value!=DclUiScreen.Clinical);SetGrabs(value==DclUiScreen.Clinical&&!Scenario.Stopped);}
            Refresh();
        }
        void SetGrabs(bool active)
        {
            if(!Scenario||Scenario.Tools==null)return;
            SetGrab(Scenario.scalpel.gameObject,active,Scenario.scalpel.IsHeld);
            foreach(var item in Scenario.Tools.Items)SetGrab(item.gameObject,active,item.IsHeld);
            if(Scenario.Trauma==null)return;
            foreach(var p in Scenario.Trauma.Packing.Pads)SetGrab(p.gameObject,active,p.item.IsHeld);
            var t=Scenario.Trauma.Tool;SetGrab(t.Applier.gameObject,active,t.Applier.IsHeld);if(t.State==DclClampState.Tray)SetGrab(t.Clamp.gameObject,active,t.Clamp.IsHeld);
        }
        static void SetGrab(GameObject item,bool active,bool held)
        {
            if(!item||held)return;
            var pickup=item.GetComponent<DclGrabItem>();if(pickup&&pickup.InteractionLocked)return;
            void Toggle(Behaviour target){var owner=target.GetComponentInParent<DclGrabItem>();if(!owner||!owner.InteractionLocked)target.enabled=active;}
            foreach(var g in item.GetComponentsInChildren<Oculus.Interaction.GrabInteractable>(true))Toggle(g);
            foreach(var h in item.GetComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(true))Toggle(h);
            foreach(var g in item.GetComponentsInChildren<Oculus.Interaction.DistanceGrabInteractable>(true))Toggle(g);
            foreach(var h in item.GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true))Toggle(h);
        }
        public void Act(DclUiCommand command,int argument=0)
        {
            audioSettings?.Command(command);
            switch(command)
            {
                case DclUiCommand.Learning:ClearQuiz();LearningIndex=0;Show(DclUiScreen.Learning);break;
                case DclUiCommand.CaseStudy:quizFromMode=false;BeginQuiz();break;
                case DclUiCommand.Practice:Remind(DclMode.Training);break;
                case DclUiCommand.Assessment:Remind(DclMode.Assessment);break;
                case DclUiCommand.Settings:Show(DclUiScreen.Settings);audioSettings?.Apply();break;
                case DclUiCommand.Exit:ExitRequested=true;
#if UNITY_EDITOR
                    if(!Application.isBatchMode)UnityEditor.EditorApplication.isPlaying=false;
#else
                    Application.Quit();
#endif
                    break;
                case DclUiCommand.MainMenu:
                case DclUiCommand.Review: // Preserve old serialized result-button commands.
                    if(Screen==DclUiScreen.Clinical&&!Scenario.Stopped)RequestHome();else ReturnToMainMenu();break;
                case DclUiCommand.Language:if(Scenario)Scenario.HandleAction(3);break;
                case DclUiCommand.BookPrevious:LearningIndex=Mathf.Max(0,LearningIndex-1);break;
                case DclUiCommand.BookNext:LearningIndex=Mathf.Min(learningBook.pages.Length-1,LearningIndex+1);break;
                case DclUiCommand.QuizAnswer:Quiz?.Choose(argument);break;
                case DclUiCommand.QuizPrevious:if(Screen==DclUiScreen.QuizResult)quizReviewIndex=Mathf.Max(0,quizReviewIndex-1);else if(Quiz!=null)Quiz.Index=Mathf.Max(0,Quiz.Index-1);break;
                case DclUiCommand.QuizNext:if(Screen==DclUiScreen.QuizResult)quizReviewIndex=Mathf.Min(Quiz.Questions.Length-1,quizReviewIndex+1);else if(Quiz!=null)Quiz.Index=Mathf.Min(Quiz.Questions.Length-1,Quiz.Index+1);break;
                case DclUiCommand.QuizSubmit:if(Quiz!=null&&Quiz.Submit()){quizReviewIndex=0;Show(DclUiScreen.QuizResult);audioSettings?.QuizResult(Quiz.Percent>=(quizBank?quizBank.passingPercent:80));}break;
                case DclUiCommand.QuizRetry:BeginQuiz();break;
                case DclUiCommand.QuizContinue:ClearQuiz();if(quizFromMode)BeginPatient();else Show(DclUiScreen.MainMenu);break;
                case DclUiCommand.PopupContinue:BeginPatient();break;
                case DclUiCommand.PopupBack:pendingReset=false;reminder.SetActive(false);break;
                case DclUiCommand.PopupQuiz:quizFromMode=true;BeginQuiz();break;
                case DclUiCommand.StartProcedure:if(Scenario&&CanStart&&!Scenario.AnyInstrumentHeld){Show(DclUiScreen.Clinical);Scenario.StartProcedure();}break;
                case DclUiCommand.ResultTab:ResultTab=Mathf.Clamp(argument,0,3);break;
                case DclUiCommand.PenaltySelect:SelectPenalty(argument);break;
                case DclUiCommand.PenaltyPrevious:if(argument==1)detailPage=Mathf.Max(0,detailPage-1);else{categoryPage=Mathf.Max(0,categoryPage-1);selectedRule=null;detailPage=0;}break;
                case DclUiCommand.PenaltyNext:if(argument==1)detailPage++;else{categoryPage++;selectedRule=null;detailPage=0;}break;
                case DclUiCommand.Retry:destination=Scenario.mode;BeginPatient();break;
                case DclUiCommand.ClinicalAction:Scenario?.HandleAction(argument);break;
                case DclUiCommand.ShowResults:ShowResults();break;
                case DclUiCommand.ConfirmHome:if(Scenario&&!Scenario.Stopped)Scenario.StopSimulation("stop_user_exit");ReturnToMainMenu();break;
                case DclUiCommand.CancelHome:homeConfirm.SetActive(false);if(!previousPause)Scenario.HandleAction(6);break;
            }
            Refresh();
        }
        void RequestHome(){previousPause=Scenario.Paused;if(!previousPause)Scenario.HandleAction(6);homeConfirm.SetActive(true);}
        void ReturnToMainMenu(){ClearQuiz();Scenario?.ReturnPlayerToSpawn();Show(DclUiScreen.MainMenu);}
        void Remind(DclMode mode){destination=mode;reminder.SetActive(true);Refresh();}
        void BeginQuiz(){ClearQuiz();Quiz=new DclQuizAttempt(quizBank);Show(DclUiScreen.Quiz);}
        void ClearQuiz(){if(Quiz!=null)Quiz.Clear();Quiz=null;quizReviewIndex=0;if(quizSummary)quizSummary.text="";if(quizExplanation)quizExplanation.text="";}
        void BeginPatient()
        {
            if(!Scenario||!Scenario.Ready){pendingReset=true;return;}
            if(Scenario.AnyInstrumentHeld){pendingReset=true;reminder.SetActive(true);reminderText.text=L("Lepaskan alat untuk memulai percobaan baru.","Release the instruments before starting a new attempt.");return;}
            Scenario.mode=destination;Scenario.guidance=Scenario.openingLabels=Scenario.openingDemonstration=destination==DclMode.Training;
            Scenario.BeginAttempt();Scenario.Recorder.Report.patient=DclPatient.Generate(unchecked((int)DateTime.UtcNow.Ticks));Show(DclUiScreen.Patient);
        }
        void ShowResults(){if(!Scenario)return;Scenario.SaveReport();Show(DclUiScreen.Results);ResultTab=0;categoryPage=detailPage=0;selectedRule=null;Refresh();}
        public void TogglePenalties(){if(Scenario&&(Scenario.Stopped||Scenario.Phase==DclPhase.Debrief))ShowResults();}
        public void PenaltyPage(int delta){categoryPage=Mathf.Max(0,categoryPage+delta);selectedRule=null;detailPage=0;ResultTab=1;Refresh();}
        public void OpenPenaltyDetail(int row){ResultTab=1;SelectPenalty(row);Refresh();}
        public void ClosePenaltyDetail(){ResultTab=0;Refresh();}
        void SelectPenalty(int row){var data=Scenario.Penalties.Tracker.Aggregates;int i=categoryPage*analysisRows.Length+row;if(i>=0&&i<data.Count){selectedRule=data[i].rule;detailPage=0;}}
        public void Refresh()
        {
            if(localized==null)return;
            if(appliedLanguage!=Language){foreach(var label in localized)label.Apply(Language);appliedLanguage=Language;}
            if(reminder&&reminder.activeSelf&&!pendingReset)reminderText.text=L("Disarankan lulus Studi Kasus (minimal 80%) sebelum ","We recommend passing Case Study (at least 80%) before ")+DclText.Get(destination==DclMode.Training?"practice":"assessment",Language)+L(". Kamu tetap boleh melanjutkan tanpa kuis.",". You may still continue without the quiz.");
            if(Screen==DclUiScreen.Learning&&learningBook&&learningBook.pages.Length>0)
            {
                LearningIndex=Mathf.Clamp(LearningIndex,0,learningBook.pages.Length-1);var p=learningBook.pages[LearningIndex];bookTitle.text=Id?p.titleId:p.titleEn;bookBody.text=Id?p.bodyId:p.bodyEn;bookImage.sprite=p.illustration;bookImage.enabled=p.illustration;bookProgress.text=(LearningIndex+1)+" / "+learningBook.pages.Length;bookBack.SetInteractable(LearningIndex>0);bookNext.SetInteractable(LearningIndex<learningBook.pages.Length-1);
            }
            if(Screen==DclUiScreen.Quiz&&Quiz!=null&&Quiz.Questions.Length>0)
            {
                var q=Quiz.Questions[Quiz.Index];quizPrompt.text=q.Prompt(Language);quizProgress.text=L("Soal ","Question ")+(Quiz.Index+1)+" / "+Quiz.Questions.Length;quizImage.sprite=q.image;quizImage.enabled=q.image;
                for(int i=0;i<4;i++){answerButtons[i].caption.text=((char)('A'+i))+". "+q.Answer(i,Language);answerButtons[i].SetBaseColor(Quiz.Answers[Quiz.Index]==i?selectedColor:normalColor);}
                quizBack.SetInteractable(Quiz.Index>0);quizNext.SetInteractable(Quiz.Index<Quiz.Questions.Length-1);quizSubmit.SetInteractable(Quiz.AllAnswered);
            }
            if(Screen==DclUiScreen.QuizResult&&Quiz!=null&&Quiz.Questions.Length>0)
            {
                quizSummary.text=Quiz.Percent.ToString("0")+"%  ·  "+Quiz.Correct+" / "+Quiz.Questions.Length+"\n"+(Quiz.Percent>=quizBank.passingPercent?L("Lulus","Passed"):L("Belum lulus","Not passed"))+L(" · Boleh mengulang atau melanjutkan."," · You may retry or continue.");
                var q=Quiz.Questions[quizReviewIndex];quizExplanation.text=L("Tinjauan soal ","Review question ")+(quizReviewIndex+1)+"\n"+q.Prompt(Language)+"\n\n"+L("Jawaban benar: ","Correct answer: ")+((char)('A'+q.correctAnswer))+". "+q.Answer(q.correctAnswer,Language)+"\n\n"+q.Explanation(Language);
            }
            if(Scenario&&Scenario.Ready)
            {
                if(Screen==DclUiScreen.Patient)RefreshPatient();
                if(Screen==DclUiScreen.Clinical)
                {
                    clinicalTitle.text=DclText.Get(Scenario.mode==DclMode.Training?"practice":"assessment",Language)+(Scenario.mode==DclMode.Training?L(" · Panduan aktif"," · Guided procedure"):L(" · Tanpa petunjuk"," · Unguided procedure"));
                    bool guided=Scenario.mode==DclMode.Training;clinicalGuidance.SetActive(guided);clinicalObjective.text=guided?Scenario.Objective:"";clinicalMetrics.text=guided?Scenario.Measures:Clock(Scenario.PlayerSeconds);clinicalStatus.text=Scenario.Status;foreach(var c in practiceControls)c.gameObject.SetActive(guided);
                    if(finishProcedure)
                    {
                        finishProcedure.gameObject.SetActive(!guided);
                        finishProcedure.SetInteractable(Scenario.FreeAssessment&&Scenario.ClinicalActive);
                    }
                }
                if(stopWarning.activeSelf)stopText.text=Scenario.Objective;
                if(Screen==DclUiScreen.Results)RefreshResults();
            }
        }
        void RefreshPatient()
        {
            var p=Scenario.Recorder.Report.patient;if(p==null)return;
            patientIdentity.text=L("Nama","Name")+": "+p.name+"\n"+L("Usia","Age")+": "+p.age+"\n"+L("Jenis kelamin: Pria","Gender: Male")+"\n"+L("Mekanisme: Trauma tumpul abdomen","Mechanism: Blunt abdominal trauma");
            patientVitals[0].text=p.systolic+"/"+p.diastolic+" <size=65%>mmHg</size>";patientVitals[1].text=p.heartRate+" <size=65%>bpm</size>";patientVitals[2].text=p.spo2+"%";patientVitals[3].text=L("Tinggi","High");patientBackground.text=p.Background(Language);
            patientContext.text=L("Tim trauma telah memilih kontrol perdarahan operatif setelah evaluasi awal. Data merupakan presentasi awal fiktif, bukan monitor fisiologi.","The trauma team has selected operative hemorrhage control after initial evaluation. Values describe a fictional initial presentation, not a physiological monitor.");
        }
        void RefreshResults()
        {
            var r=Scenario.Recorder.Report;for(int i=0;i<resultPages.Length;i++){resultPages[i].SetActive(i==ResultTab);resultTabs[i].SetBaseColor(i==ResultTab?selectedColor:normalColor);}
            resultScore.text=r.complete?r.combinedScore.ToString("0"):"—";resultState.text=r.complete?(r.submitted&&!r.allStepsComplete?L("Dikirim","Submitted"):L("Selesai","Completed")):L("Dihentikan","Stopped");
            timeValue.text=Clock(Scenario.PlayerSeconds);timeFeedback.text=r.submitted&&!r.allStepsComplete?L("Tinjau langkah yang belum terlaksana","Review the missing procedure steps"):!r.complete?L("Berhenti sebelum selesai","Stopped before completion"):Scenario.PlayerSeconds<=withinTargetSeconds?L("Dalam target waktu prototipe","Within prototype time target"):Scenario.PlayerSeconds<=reviewTargetSeconds?L("Alur kerja dapat lebih efisien","Workflow could be more efficient"):L("Tinjau kembali urutan prosedur","Review the procedure sequence");
            safetyValue.text=r.safetyIndex<0?"N/A":r.safetyIndex+"/100";safetyFeedback.text=r.penaltyTotal+L(" poin penalti · ukuran prototipe"," penalty points · prototype measure");DclPenaltyChart.Refresh(Scenario,topRows,topFills,topNames,topValues);penaltyEmpty.gameObject.SetActive(Scenario.Penalties.Tracker.Aggregates.Count==0);
            if(ResultTab==1)RefreshAnalysis();if(ResultTab==2)recommendationText.text=DclPenaltyChart.Recommendations(Scenario);if(ResultTab==3)additionalText.text=AdditionalData();
        }
        void RefreshAnalysis()
        {
            var all=Scenario.Penalties.Tracker.Aggregates;int pages=Mathf.Max(1,(all.Count+analysisRows.Length-1)/analysisRows.Length);categoryPage=Mathf.Clamp(categoryPage,0,pages-1);penaltyPage.text=(categoryPage+1)+" / "+pages;categoryPrevious.SetInteractable(categoryPage>0);categoryNext.SetInteractable(categoryPage<pages-1);
            if(selectedRule==null&&all.Count>0)selectedRule=all[categoryPage*analysisRows.Length].rule;
            for(int n=0;n<analysisRows.Length;n++){int i=categoryPage*analysisRows.Length+n;analysisRows[n].gameObject.SetActive(i<all.Count);if(i>=all.Count)continue;var a=all[i];analysisLabels[n].text=a.rule+" · "+DclPenaltyText.Name(a.rule,Language)+"\n"+a.count+L(" kejadian · ",a.count==1?" event · ":" events · ")+a.points+"p";analysisRows[n].SetBaseColor(a.rule==selectedRule?selectedColor:listRowColor);}
            if(all.Count==0){detailPrevious.SetInteractable(false);detailNext.SetInteractable(false);penaltyDetail.text=L("Tidak ada kesalahan terdeteksi dalam kategori yang dinilai.","No errors detected within the assessed categories.");return;}
            if(selectedRule==null)selectedRule=all[0].rule;var incidents=Scenario.Penalties.Tracker.Incidents;int count=0;foreach(var i in incidents)if(i.rule==selectedRule)count++;
            int detailPages=Mathf.Max(1,count);detailPage=Mathf.Clamp(detailPage,0,detailPages-1);detailPrevious.SetInteractable(detailPage>0);detailNext.SetInteractable(detailPage<detailPages-1);
            var text=new StringBuilder();text.AppendLine(selectedRule+" · "+DclPenaltyText.Name(selectedRule,Language));text.AppendLine(DclPenaltyChart.Trigger(selectedRule,Language));text.AppendLine();int index=0;
            foreach(var i in incidents)if(i.rule==selectedRule){int slot=index++;if(slot!=detailPage)continue;text.AppendLine(Clock(i.started)+" · "+DclPenaltyChart.Phase(i.phase,Language));text.AppendLine(L("Sasaran: ","Target: ")+DclText.Entity(i.target,Language)+" · "+DclText.Entity(i.tool,Language)+" · "+i.points+"p");text.AppendLine(i.resolved?L("Sudah dikoreksi","Corrected"):L("Tercatat","Recorded"));text.AppendLine();}
            text.AppendLine(DclPenaltyText.Advice(selectedRule,Language));text.AppendLine("\n"+(detailPage+1)+" / "+detailPages);penaltyDetail.text=text.ToString();
        }
        string AdditionalData()
        {
            var r=Scenario.Recorder.Report;if(r.submitted)return AssessmentData(r);var s=new StringBuilder();string[] names={L("1 · Insisi","1 · Incision"),L("2 · Evakuasi","2 · Evacuation"),L("3 · Tamponade kasa","3 · Packing"),"4 · Pringle"};
            for(int p=0;p<4;p++){int total=0,count=0;string phase=p==0?"Incision":p==1?"Evacuation":p==2?"Packing":"Pringle";foreach(var i in Scenario.Penalties.Tracker.Incidents)if(i.phase==phase){total+=i.points;count++;}s.AppendLine(names[p]+"  "+Clock(r.phaseActiveSeconds[p])+" · "+count+L(" kejadian / "," events / ")+total+"p");}
            if(r.stopped){s.AppendLine();s.AppendLine(Scenario.StopExplanation);}
            s.AppendLine();s.AppendLine(L("Bantuan akses: ","Assisted access: ")+Clock(r.assistedAccessSeconds)+L(" · Jeda: "," · Paused: ")+Clock(r.pauseSeconds));s.AppendLine(L("Durasi prosedur termasuk jeda: ","Procedure duration including pauses: ")+Clock(r.procedureWallSeconds));s.AppendLine(L("Akurasi insisi: ","Incision: ")+r.incisionScore.ToString("0.0")+"/100 · "+r.deviationMm.ToString("0.0")+" mm · "+r.coverage.ToString("P0"));s.AppendLine(L("Skor evakuasi / tamponade kasa / Pringle: ","Evacuation / packing / Pringle scores: ")+r.evacuationScore.ToString("0")+" / "+r.packingScore.ToString("0")+" / "+r.pringleScore.ToString("0"));
            s.AppendLine(L("Oklusi kumulatif: ","Cumulative occlusion: ")+r.occlusionSeconds.ToString("0.0")+"s · "+r.clampErrorMm.ToString("0.0")+" mm / "+r.clampAngleDegrees.ToString("0.0")+"°");s.AppendLine(L("Cairan ditambah / dihisap: ","Liquid added / aspirated: ")+r.bloodAdded.ToString("0.00")+" / "+(r.bloodRemoved-r.autoClearedBlood).ToString("0.00")+L(" unit simulasi (bukan mL)"," simulation units (not mL)"));s.AppendLine(L("Bantuan diminta: ","Requested hints: ")+r.hints+" · "+DclText.Get(r.mode==nameof(DclMode.Training)?"practice":"assessment",Language));int active=0,unavailable=0;foreach(var c in Scenario.Penalties.Coverage){if(c.status=="active")active++;else unavailable++;}s.AppendLine(L("Kategori dinilai: ","Assessed categories: ")+active+L(" · Belum dinilai/nonaktif: "," · Unassessed/disabled: ")+unavailable);s.Append(L("Gaya jaringan dan fisiologi belum diukur.","Tissue forces and physiology are not measured."));return s.ToString();
        }
        string AssessmentData(DclSessionReport r)
        {
            var s=new StringBuilder();
            s.AppendLine(L("Insisi: ","Incision: ")+r.incisionScore.ToString("0")+L(" | Evakuasi: "," | Evacuation: ")+r.evacuationScore.ToString("0"));
            s.AppendLine(L("Packing: ","Packing: ")+r.packingScore.ToString("0")+" | Pringle: "+r.pringleScore.ToString("0"));
            s.AppendLine(L("Waktu aktif: ","Active time: ")+Clock(r.playerActiveSeconds));
            s.AppendLine(L("Skor dasar: ","Base score: ")+r.rawScore.ToString("0.0")+"/100");
            s.AppendLine(L("Pengurangan urutan: ","Sequence deduction: ")+r.orderScoreDeduction.ToString("0")+L(" | Posisi: "," | Placement: ")+r.placementScoreDeduction.ToString("0"));
            s.AppendLine(L("Skor akhir: ","Final score: ")+r.combinedScore.ToString("0.0")+"/100");
            s.AppendLine(r.allStepsComplete?L("Seluruh langkah terlaksana.","All steps performed."):L("Langkah belum lengkap:","Missing steps:"));
            foreach(var step in r.missingSteps)
            {
                string name=step=="evacuation"?L("Evakuasi darah dan bekuan","Blood and clot evacuation"):
                    step=="packing"?L("Packing empat kuadran","Four-quadrant packing"):
                    step=="pringle_apply"?L("Pemasangan klem efektif","Effective clamp application"):
                    step=="pringle_observe"?L("Observasi respons klem","Clamp response observation"):
                    step=="pringle_compress"?L("Kompresi sumber perdarahan","Bleeding-source compression"):
                    step=="pringle_remove"?L("Pelepasan dan pengembalian klem","Clamp release and return"):
                    L("Evakuasi darah sisa","Residual blood evacuation");
                s.AppendLine("- "+name);
            }
            return s.ToString();
        }
        public static string Clock(float seconds){int n=Mathf.Max(0,Mathf.FloorToInt(seconds));return (n/60).ToString("00")+":"+(n%60).ToString("00");}
        public void Suspend(){canvas.enabled=false;GetComponent<DclUiInput>().enabled=false;}
        public void Resume(){canvas.enabled=true;GetComponent<DclUiInput>().enabled=true;}
        public void Dispose(){Scenario=null;ClearQuiz();}
    }
}
