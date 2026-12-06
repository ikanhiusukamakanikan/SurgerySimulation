#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEngine;
namespace Surgery
{
    public sealed class DclUiPlayChecks : MonoBehaviour
    {
        public DclScenarioController scenario;
        int checks;
        readonly System.Collections.Generic.List<string> layoutErrors=new System.Collections.Generic.List<string>();
        void Check(bool value,string message){checks++;if(!value)throw new Exception("Authored UI check failed: "+message);}
        void CheckVisibleText(DclProcedureUi ui,string context)
        {
            Canvas.ForceUpdateCanvases();foreach(var label in ui.GetComponentsInChildren<TMP_Text>())
            {label.ForceMeshUpdate();checks++;if(label.isTextOverflowing){if(layoutErrors.Count==0)CapturePanel("Library/dcl-ui-overflow.png",ui);layoutErrors.Add(context+" / "+label.name);}}
        }
        void CheckMenuLanguage(DclProcedureUi ui,bool id)
        {
            scenario.language=id?DclLanguage.Indonesian:DclLanguage.English;ui.Refresh();
            string[] expected=id?new[]{"Mode Belajar","Studi Kasus","Mode Latihan","Mode Ujian"}:new[]{"Learning Mode","Case Study","Practice Mode","Assessment Mode"};
            var commands=new[]{DclUiCommand.Learning,DclUiCommand.CaseStudy,DclUiCommand.Practice,DclUiCommand.Assessment};
            var actions=ui.screens[(int)DclUiScreen.MainMenu].GetComponentsInChildren<DclUiAction>(true);
            string[] english={"Learning Mode","Case Study","Practice Mode","Assessment Mode"};
            for(int i=0;i<commands.Length;i++)
            {
                var action=Array.Find(actions,a=>a.command==commands[i]);
                var title=Array.Find(action.GetComponentsInChildren<DclUiLabel>(true),l=>l.english==english[i]);
                Check(title&&title.label.text==expected[i],"localized menu caption: "+expected[i]);
            }
            foreach(var label in ui.GetComponentsInChildren<DclUiLabel>(true))Check(label.label.text==(id?label.indonesian:label.english),"every static label follows the selected language: "+label.name);
        }
        void CheckClinicalCopy(DclProcedureUi ui)
        {
            var language=scenario.language;
            string[] objectives={"cut","clear_blade","clear_applier","organ_restore","deep","retract","clean","pack_objective","pringle_apply","pringle_observe","pringle_compress","pringle_remove","pringle_suction","temporary_control"};
            string[] statuses={"idle","air","fluid","blocked","pack_ready","pack_path","pack_blocked","pack_position","pack_effective","assistant_access","clamp_load","clamp_loaded","clamp_coupling","clamp_position","clamp_returned","clamp_closed","clamp_early","bleed_reduced","bleed_rebound","recheck_flow","residual_suction","hint1","hint2cut","hint2clean","hint2pack","hint2pringle"};
            for(int l=0;l<2;l++)
            {
                scenario.language=(DclLanguage)l;ui.Refresh();
                foreach(var key in objectives){ui.clinicalObjective.text=DclText.Get(key,scenario.language);CheckVisibleText(ui,"clinical objective "+key+" / "+l);}
                ui.Refresh();foreach(var key in statuses){ui.clinicalStatus.text=DclText.Get(key,scenario.language);CheckVisibleText(ui,"clinical status "+key+" / "+l);}
            }
            scenario.language=language;ui.Refresh();
        }
        IEnumerator Start()
        {
            var routine=Run();while(true)
            {
                object item;try{if(!routine.MoveNext())break;item=routine.Current;}catch(Exception e){Debug.LogException(e);File.WriteAllText("Library/dcl-ui-flow-checks.txt","FAIL: "+e);if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(1);yield break;}yield return item;
            }
            File.WriteAllText("Library/dcl-ui-flow-checks.txt","PASS: "+checks+" authored UI, navigation, transient quiz, patient, strict assessment, timing, warning, result tabs, sprites and input checks.");Debug.Log("DCL AUTHORED UI FLOW PASSED: "+checks);if(Application.isBatchMode)UnityEditor.EditorApplication.Exit(0);else UnityEditor.EditorApplication.isPlaying=false;
        }
        public static void CapturePanel(string path,DclProcedureUi ui)
        {
            foreach(var line in ui.GetComponent<DclUiInput>().pointers)line.enabled=false;
            var c=Camera.main;var old=new Pose(c.transform.position,c.transform.rotation);float fov=c.fieldOfView;
            // Screens/modals can have their own authored scene poses. Frame the
            // active panel rather than the common canvas origin.
            var panel=ui.homeConfirm.activeSelf?ui.homeConfirm.transform:ui.stopWarning.activeSelf?ui.stopWarning.transform:ui.reminder.activeSelf?ui.reminder.transform:ui.screens[(int)ui.Screen].transform;
            c.transform.SetPositionAndRotation(panel.position-panel.forward*1.5f,panel.rotation);c.fieldOfView=40;
            Canvas.ForceUpdateCanvases();foreach(var label in ui.GetComponentsInChildren<TMP_Text>())label.ForceMeshUpdate();
            DclProcedurePlayChecks.Capture(path);c.transform.SetPositionAndRotation(old.position,old.rotation);c.fieldOfView=fov;
        }
        IEnumerator Run()
        {
            float deadline=Time.realtimeSinceStartup+60;while(!scenario.Ready&&string.IsNullOrEmpty(scenario.SetupError)&&Time.realtimeSinceStartup<deadline)yield return null;
            Check(scenario.Ready,"patient initializes with authored UI: "+scenario.SetupError);var ui=scenario.View;yield return null;
            // This editor suite can run while another app has focus. Keep UI/input locks active.
            scenario.SendMessage("OnApplicationFocus",true);
            Check(ui&&ui.Screen==DclUiScreen.MainMenu,"application opens Main Menu");Check(scenario.Paused&&scenario.PlayerSeconds==0,"menus lock clinical input and clocks");
            CheckMenuLanguage(ui,true);CapturePanel("Library/dcl-ui-main-id.png",ui);CheckMenuLanguage(ui,false);
            Check(!ui.AllowsPlayerMovement,"main menu locks locomotion");
            if(scenario.Tools.Equipment)foreach(var instrument in scenario.Tools.Equipment.Instruments)
                Check(!instrument.GetComponent<Oculus.Interaction.GrabInteractable>().enabled,"main menu locks imported "+instrument.name);
            var view=Camera.main.transform;var viewPose=new Pose(view.position,view.rotation);
            var panelPose=new Pose(ui.transform.position,ui.transform.rotation);
            view.SetPositionAndRotation(view.position+Vector3.right*0.3f,Quaternion.Euler(12,25,0)*view.rotation);
            yield return null; // Batch mode does not resume WaitForEndOfFrame.
            Check(Vector3.Distance(ui.transform.position,panelPose.position)<0.001f&&Quaternion.Angle(ui.transform.rotation,panelPose.rotation)<0.1f,"world UI stays fixed when the camera moves and rotates");
            ui.Show(DclUiScreen.Settings);ui.Show(DclUiScreen.MainMenu);
            Check(Vector3.Distance(ui.transform.position,panelPose.position)<0.001f&&Quaternion.Angle(ui.transform.rotation,panelPose.rotation)<0.1f,"changing menus does not reposition world UI toward the camera");
            view.SetPositionAndRotation(viewPose.position,viewPose.rotation);yield return null;
            int objects=ui.GetComponentsInChildren<RectTransform>(true).Length;
            scenario.StartProcedure();Check(scenario.Phase==DclPhase.Briefing,"direct Start cannot bypass briefing/interface lock");
            scenario.language=DclLanguage.English;ui.Refresh();CapturePanel("Library/dcl-ui-main-en.png",ui);
            var input=ui.GetComponent<DclUiInput>();input.enabled=false;
            var learn=ui.screens[0].GetComponentsInChildren<DclUiAction>();DclUiAction learnButton=Array.Find(learn,a=>a.command==DclUiCommand.Learning);
            var feedback=learnButton.GetComponent<DclButtonFeedback>();Check(feedback,"button has DOTween feedback");
            var buttonScale=learnButton.transform.localScale;var buttonColor=learnButton.button.image.color;
            var pointerA=new UnityEngine.EventSystems.PointerEventData(input.eventSystem){pointerId=20};
            var pointerB=new UnityEngine.EventSystems.PointerEventData(input.eventSystem){pointerId=21};
            float oldTimeScale=Time.timeScale;
            try
            {
                Time.timeScale=0;feedback.OnPointerEnter(pointerA);yield return new WaitForSecondsRealtime(0.2f);
                Check(Vector3.Distance(learnButton.transform.localScale,buttonScale*feedback.hoverScale)<0.001f,"hover grows in paused UI using unscaled DOTween time");
                Check(Vector4.Distance(learnButton.button.image.color,feedback.hoverColor)<0.02f&&learnButton.caption.color.r>0.95f,"hover uses strong blue with white readable text");
                feedback.OnPointerEnter(pointerB);feedback.OnPointerExit(pointerA);yield return new WaitForSecondsRealtime(0.2f);
                Check(learnButton.transform.localScale.x>buttonScale.x,"one controller leaving preserves the other controller's hover");
                feedback.OnPointerDown(pointerB);yield return new WaitForSecondsRealtime(0.08f);
                Check(learnButton.transform.localScale.x<buttonScale.x&&learnButton.caption.color.r<0.1f,"press compresses and uses dark text on gold");
                feedback.OnPointerUp(pointerB);feedback.PlayClick();yield return new WaitForSecondsRealtime(0.13f);
                Check(learnButton.transform.localScale.x>buttonScale.x,"click produces a visible bounce");
                yield return new WaitForSecondsRealtime(0.4f);feedback.OnPointerExit(pointerB);yield return new WaitForSecondsRealtime(0.2f);
                Check(Vector3.Distance(learnButton.transform.localScale,buttonScale)<0.001f&&Vector4.Distance(learnButton.button.image.color,buttonColor)<0.02f,"hover exit restores the authored scale and color without accumulation");
            }
            finally{Time.timeScale=oldTimeScale;}
            Check(input.pointers[2].useWorldSpace&&input.pointers[2].widthMultiplier>=0.004f,"controller ray uses visible world-space width");
            var panel=(RectTransform)ui.canvas.transform;
            var panelPoint=panel.TransformPoint(new Vector3(panel.rect.xMax-8,panel.rect.yMax-8,0));
            Physics.SyncTransforms();input.Ray(2,new Ray(panelPoint-panel.forward,panel.forward),false);
            Check(input.pointers[2].enabled&&Vector3.Distance(input.pointers[2].GetPosition(1),panelPoint)<0.01f,"controller ray stops at plain UI panel without a button collider");
            Physics.SyncTransforms();var clickRay=new Ray(learnButton.transform.position-ui.transform.forward,ui.transform.forward);input.Ray(0,clickRay,false);input.Ray(0,clickRay,true);input.Ray(0,clickRay,false);yield return new WaitForSecondsRealtime(0.16f);
            Check(ui.Screen==DclUiScreen.Learning,"native authored Button receives a ray press/release");Check(ui.LearningIndex==0&&ui.bookImage.sprite,"learning opens one illustrated page");Check(!ui.bookBack.button.interactable,"first page disables previous");
            Check(!ui.AllowsPlayerMovement,"learning UI locks locomotion");
            ui.Act(DclUiCommand.MainMenu);
            var blocker=new GameObject("Decorative UI collider regression");blocker.layer=5;
            blocker.transform.position=clickRay.GetPoint(0.5f);blocker.AddComponent<SphereCollider>().radius=0.04f;
            Physics.SyncTransforms();input.Ray(2,clickRay,false);input.Ray(2,clickRay,true);input.Ray(2,clickRay,false);yield return new WaitForSecondsRealtime(0.16f);
            Check(ui.Screen==DclUiScreen.Learning,"controller ray skips decorative colliders and activates the button");
            Destroy(blocker);
            for(int i=0;i<ui.learningBook.pages.Length;i++)ui.Act(DclUiCommand.BookNext);
            Check(ui.LearningIndex==ui.learningBook.pages.Length-1&&!ui.bookNext.button.interactable,"last page disables next");ui.Act(DclUiCommand.BookPrevious);Check(ui.LearningIndex==ui.learningBook.pages.Length-2,"book supports Back");CapturePanel("Library/dcl-ui-learning-en.png",ui);
            ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.CaseStudy);
            Check(ui.Quiz.Questions.Length==10&&!ui.quizSubmit.button.interactable,"ten questions require answers before submit");Check(!ui.AllowsPlayerMovement,"case study locks locomotion");
            for(int i=0;i<10;i++){int correct=ui.Quiz.Questions[i].correctAnswer;ui.Act(DclUiCommand.QuizAnswer,i<8?correct:(correct+1)%4);if(i<9)ui.Act(DclUiCommand.QuizNext);}
            Check(ui.quizSubmit.button.interactable,"all answered enables submit");ui.Act(DclUiCommand.QuizSubmit);Check(ui.Screen==DclUiScreen.QuizResult&&ui.Quiz.Percent==80,"eight of ten reaches exact 80 percent threshold");CapturePanel("Library/dcl-ui-quiz-result-en.png",ui);
            ui.Act(DclUiCommand.QuizRetry);Check(ui.Quiz!=null&&!ui.Quiz.Submitted&&!ui.Quiz.AllAnswered,"retry clears temporary answers");CapturePanel("Library/dcl-ui-quiz-en.png",ui);
            ui.Act(DclUiCommand.MainMenu);Check(ui.Quiz==null,"leaving quiz discards its temporary result");
            ui.Act(DclUiCommand.Assessment);Check(ui.reminder.activeSelf&&scenario.Phase==DclPhase.Briefing,"assessment displays optional Case Study reminder");ui.Act(DclUiCommand.PopupQuiz);
            for(int i=0;i<10;i++){ui.Act(DclUiCommand.QuizAnswer,(ui.Quiz.Questions[i].correctAnswer+1)%4);if(i<9)ui.Act(DclUiCommand.QuizNext);}ui.Act(DclUiCommand.QuizSubmit);Check(ui.Quiz.Percent==0,"incorrect attempt shows actual zero score");
            ui.Act(DclUiCommand.QuizContinue);Check(ui.Screen==DclUiScreen.Patient&&ui.Quiz==null&&scenario.mode==DclMode.Assessment,"failed quiz may continue to the chosen assessment, with no retained quiz result");Check(!ui.AllowsPlayerMovement,"patient details lock locomotion");
            var patient=scenario.Recorder.Report.patient;Check(patient!=null&&patient.age>=19&&patient.age<=28&&patient.gender=="Male"&&patient.mechanism=="Blunt abdominal trauma","patient identity follows the requested case");
            string identity=patient.name;scenario.HandleAction(3);ui.Refresh();Check(scenario.Recorder.Report.patient.name==identity,"language change preserves patient identity");
            var diagnosis=Array.Find(ui.GetComponentsInChildren<DclUiLabel>(true),l=>l.english.Contains("Superficial Liver Laceration"));
            Check(diagnosis&&diagnosis.label.text.Contains("Laserasi Hati Ringan")&&diagnosis.label.text.Contains("<i>(Superficial Liver Laceration)</i>"),"Indonesian diagnosis includes the requested italic English term");
            Check(patient.suspectedInjury=="Superficial Liver Laceration","recorded patient diagnosis matches the UI");CapturePanel("Library/dcl-ui-patient-id.png",ui);
            scenario.HandleAction(3);ui.Refresh();Check(diagnosis.label.text=="<b>Superficial Liver Laceration</b>","English diagnosis follows the selected language");CapturePanel("Library/dcl-ui-patient-en.png",ui);
            for(int i=0;i<80;i++){var p=DclPatient.Generate(i);Check(p.age>=19&&p.age<=28&&p.systolic>p.diastolic&&p.backgroundIndex>=0&&p.backgroundIndex<5,"randomized patient is valid seed "+i);}
            Check(scenario.PlayerSeconds==0,"briefing adds no operation time");ui.Act(DclUiCommand.StartProcedure);yield return null;Check(scenario.Phase==DclPhase.Incision&&!scenario.Paused,"patient Start enters phase one");
            Check(!scenario.guidance&&!scenario.openingLabels&&!scenario.openingDemonstration&&!ui.clinicalGuidance.activeSelf,"assessment hides all procedural guidance");
            float activeDeadline=Time.realtimeSinceStartup+5;
            while(!scenario.ClinicalActive&&!scenario.Paused&&!scenario.Stopped&&Time.realtimeSinceStartup<activeDeadline)yield return null;
            Check(ui.AllowsPlayerMovement,"starting simulation unlocks locomotion; clinical="+scenario.ClinicalActive+", screen="+ui.Screen+", delta="+Time.unscaledDeltaTime);
            var monitorChecks=DclPatientMonitorPlayChecks.Run(scenario,ui,Check);
            while(monitorChecks.MoveNext())yield return monitorChecks.Current;
            if(scenario.Tools.Equipment)foreach(var instrument in scenario.Tools.Equipment.Instruments)
                Check(instrument.GetComponent<Oculus.Interaction.GrabInteractable>().enabled,"clinical UI enables imported "+instrument.name);
            scenario.HandleAction(2);scenario.HandleAction(4);scenario.HandleAction(5);scenario.HandleAction(7);Check(!scenario.guidance&&scenario.Recorder.Report.hints==0,"controller rejects attempts to enable assessment hints");
            ui.Act(DclUiCommand.MainMenu);Check(ui.homeConfirm.activeSelf&&scenario.Paused,"leaving an active attempt requires an explicit paused decision");Check(!ui.AllowsPlayerMovement,"confirmation popup locks locomotion");float before=scenario.PlayerSeconds;yield return new WaitForSecondsRealtime(.1f);Check(scenario.PlayerSeconds==before,"confirmation popup freezes scored time");
            ui.Act(DclUiCommand.CancelHome);yield return null;Check(!scenario.Paused,"cancel resumes clinical session");ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.ConfirmHome);yield return null;Check(ui.Screen==DclUiScreen.MainMenu&&scenario.Stopped&&!ui.stopWarning.activeSelf,"confirmed return ends the attempt without reopening its warning over the menu");
            ui.Act(DclUiCommand.Practice);Check(ui.reminder.activeSelf,"practice also displays the advisory popup");CapturePanel("Library/dcl-ui-reminder-en.png",ui);ui.Act(DclUiCommand.PopupContinue);Check(ui.Screen==DclUiScreen.Patient&&scenario.mode==DclMode.Training,"practice bypass works without a quiz");ui.Act(DclUiCommand.StartProcedure);yield return null;
            Check(scenario.guidance&&ui.clinicalGuidance.activeSelf,"practice enables guided content");CheckClinicalCopy(ui);DclWaypointPlayChecks.Run(scenario,Check);float phaseTime=scenario.PlayerSeconds;yield return new WaitForSecondsRealtime(.12f);Check(scenario.PlayerSeconds>phaseTime,"active operation time advances");
            ui.canvas.enabled=false;DclProcedurePlayChecks.CaptureField("Library/dcl-ui-incision-field.png",scenario.Access.Frame);ui.canvas.enabled=true;
            CapturePanel("Library/dcl-ui-clinical-en.png",ui);
            ui.Act(DclUiCommand.ClinicalAction,4);Check(!scenario.openingLabels,"Practice can toggle assisted access labels");ui.Act(DclUiCommand.ClinicalAction,4);
            for(int i=1;i<=8;i++)scenario.Penalties.Record("ui-test:"+i,(DclPenaltyKind)i,"target","tool","test fixture");scenario.StopSimulation("stop_unsupported_injury","ui-test","Liver");yield return null;
            Check(ui.stopWarning.activeSelf&&scenario.Stopped,"unsupported injury opens terminal warning");CapturePanel("Library/dcl-ui-warning-en.png",ui);ui.Act(DclUiCommand.ShowResults);yield return null;
            Check(ui.Screen==DclUiScreen.Results&&ui.resultState.text=="Stopped"&&ui.resultScore.text=="—","stopped session never receives a completed task score");Check(ui.timeFeedback.text.Contains("Stopped"),"short stopped attempt receives no speed praise");
            int rows=0;foreach(var row in ui.topRows)if(row.activeSelf)rows++;Check(rows==4&&ui.topFills[0].fillAmount==1,"overview shows four weighted bars on a common scale");CapturePanel("Library/dcl-ui-results-stopped-en.png",ui);
            ui.Act(DclUiCommand.ResultTab,1);Check(ui.analysisRows[0].gameObject.activeSelf&&ui.penaltyDetail.text.Length>20,"penalty analysis includes actionable incident details");ui.Act(DclUiCommand.PenaltyNext);Check(ui.penaltyPage.text.StartsWith("2"),"analysis pages through every category");CapturePanel("Library/dcl-ui-analysis-en.png",ui);
            ui.Act(DclUiCommand.ResultTab,2);Check(ui.recommendationText.text.Contains(DclPenaltyText.Name(scenario.Penalties.Tracker.Aggregates[0].rule,scenario.language)),"recommendations prioritize the highest-impact error");CapturePanel("Library/dcl-ui-recommendations-en.png",ui);
            ui.Act(DclUiCommand.ResultTab,3);Check(ui.additionalText.text.Contains("Incision")&&ui.additionalText.text.Contains("simulation units"),"additional data exposes phase timing and honest fluid units");
            float sum=0;foreach(var t in scenario.Recorder.Report.phaseActiveSeconds)sum+=t;Check(Mathf.Abs(sum-scenario.PlayerSeconds)<.001f,"active phase sum equals displayed procedure time");CapturePanel("Library/dcl-ui-additional-en.png",ui);
            string report=JsonUtility.ToJson(scenario.Recorder.Report);Check(!report.ToLowerInvariant().Contains("quiz")&&!report.Contains("correctAnswer"),"operation report contains no quiz data");Check(report.Contains(patient.measurementContext),"patient measurement context remains explicit in the report");
            var resultMenu=Array.Find(ui.screens[(int)DclUiScreen.Results].GetComponentsInChildren<DclUiAction>(true),a=>a.command==DclUiCommand.MainMenu);
            Check(resultMenu&&resultMenu.caption.text=="Main Menu","authored result button is localized as Main Menu in English");resultMenu.Press();yield return new WaitForSecondsRealtime(.16f);
            Check(ui.Screen==DclUiScreen.MainMenu,"the result Main Menu button opens the menu without opening Learning");
            ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.Settings);var audio=ui.audioSettings;float[] original=new float[3];bool[] existed=new bool[3];string[] channels={"MasterVolume","BgmVolume","SfxVolume"};
            for(int i=0;i<3;i++){existed[i]=PlayerPrefs.HasKey("Dcl.Audio."+channels[i]);original[i]=PlayerPrefs.GetFloat("Dcl.Audio."+channels[i],i==0?.85f:.65f);audio.sliders[i].value=.5f;Check(audio.mixer.GetFloat(channels[i],out float db)&&Mathf.Abs(db+6.0206f)<.1f,"volume slider controls mixer bus "+channels[i]);}
            CapturePanel("Library/dcl-ui-settings-en.png",ui);audio.sliders[0].value=0;Check(audio.mixer.GetFloat(channels[0],out float mute)&&mute==-80,"master zero mutes the mixer");
            Physics.SyncTransforms();var sliderPoint=audio.sliders[0].transform.TransformPoint(new Vector3(153.5f,0,0));var sliderRay=new Ray(sliderPoint-ui.transform.forward,ui.transform.forward);input.Ray(1,sliderRay,true);input.Ray(1,sliderRay,false);Check(Mathf.Abs(audio.sliders[0].value-.75f)<.01f,"ray interaction drags the actual volume Slider");
            for(int i=0;i<3;i++){audio.sliders[i].value=original[i];if(!existed[i])PlayerPrefs.DeleteKey("Dcl.Audio."+channels[i]);}
            ui.Act(DclUiCommand.MainMenu);scenario.HandleAction(3);ui.Refresh();CapturePanel("Library/dcl-ui-main-id.png",ui);Check(ui.GetComponentsInChildren<RectTransform>(true).Length==objects,"navigation never recreates the authored UI hierarchy");
            var image=ui.topFills[0];var saved=image.sprite;image.sprite=ui.bookImage.sprite;ui.Refresh();Check(image.sprite==ui.bookImage.sprite,"designer sprite replacement is not overwritten by the presenter");image.sprite=saved;
            ui.Act(DclUiCommand.Practice);ui.Act(DclUiCommand.PopupContinue);ui.Act(DclUiCommand.StartProcedure);yield return null;
            typeof(DclScenarioController).GetProperty("Phase").SetValue(scenario,DclPhase.Debrief);scenario.Recorder.Report.complete=true;scenario.Recorder.Report.combinedScore=84;yield return null;
            Check(ui.Screen==DclUiScreen.Results&&ui.resultState.text=="Selesai"&&ui.resultScore.text=="84","Indonesian completed result displays Selesai with the task score");CapturePanel("Library/dcl-ui-results-completed-id.png",ui);
            Check(resultMenu.caption.text=="Menu Utama","authored result button is localized as Menu Utama in Indonesian");
            for(int language=0;language<2;language++)
            {
                ui.Act(DclUiCommand.MainMenu);CheckVisibleText(ui,"menu");ui.Act(DclUiCommand.Settings);CheckVisibleText(ui,"settings");ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.Learning);
                for(int page=0;page<ui.learningBook.pages.Length;page++){CheckVisibleText(ui,"lesson "+page);if(page==2&&language==1)CapturePanel("Library/dcl-ui-learning-incision-en.png",ui);ui.Act(DclUiCommand.BookNext);}
                ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.CaseStudy);
                for(int q=0;q<10;q++){CheckVisibleText(ui,"question "+q);ui.Act(DclUiCommand.QuizAnswer,ui.Quiz.Questions[q].correctAnswer);ui.Act(DclUiCommand.QuizNext);}
                ui.Act(DclUiCommand.QuizSubmit);CheckVisibleText(ui,"quiz result");
                ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.Practice);CheckVisibleText(ui,"reminder");ui.Act(DclUiCommand.PopupContinue);CheckVisibleText(ui,"patient");
                ui.Act(DclUiCommand.StartProcedure);scenario.StopSimulation("stop_user_exit");yield return null;CheckVisibleText(ui,"warning");ui.Act(DclUiCommand.ShowResults);
                for(int tab=0;tab<4;tab++){ui.Act(DclUiCommand.ResultTab,tab);CheckVisibleText(ui,"result tab "+tab);}
                var tracker=scenario.Penalties.Tracker;
                foreach(var rule in scenario.profile.penaltyProfile.rules)for(int occurrence=0;occurrence<2;occurrence++)tracker.Record("layout:"+rule.kind+occurrence,rule.kind,DclPhase.Pringle,123,"Ligamentum hepatoduodenale","Bulldog applier","UI layout fixture");
                ui.Act(DclUiCommand.ResultTab,1);
                for(int category=0;category<5;category++){for(int row=0;row<4;row++){ui.Act(DclUiCommand.PenaltySelect,row);CheckVisibleText(ui,"penalty category "+category+" / "+row);ui.Act(DclUiCommand.PenaltyNext,1);CheckVisibleText(ui,"next incident");}ui.Act(DclUiCommand.PenaltyNext);}
                tracker.Reset();tracker.Record("occlusion-layout",DclPenaltyKind.ProlongedOcclusion,DclPhase.Pringle,123);tracker.Duration("occlusion-layout",123,150,true);ui.Act(DclUiCommand.ResultTab,0);CheckVisibleText(ui,"occlusion duration bar");
                ui.Act(DclUiCommand.MainMenu);scenario.HandleAction(3);ui.Refresh();
            }
            Check(layoutErrors.Count==0,"bilingual text fits its authored bounds:\n"+string.Join("\n",layoutErrors));
            ui.Act(DclUiCommand.MainMenu);ui.Act(DclUiCommand.Exit);Check(ui.ExitRequested,"Exit routes to application shutdown (suppressed in batch checks)");
        }
    }
}
#endif
