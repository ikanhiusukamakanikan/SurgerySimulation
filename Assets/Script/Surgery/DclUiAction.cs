using TMPro;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
namespace Surgery
{
    public enum DclUiCommand
    {Learning,CaseStudy,Practice,Assessment,Settings,Exit,MainMenu,Language,BookPrevious,BookNext,QuizAnswer,QuizPrevious,QuizNext,QuizSubmit,QuizRetry,QuizContinue,PopupContinue,PopupBack,PopupQuiz,StartProcedure,ResultTab,PenaltySelect,PenaltyPrevious,PenaltyNext,Retry,Review,ClinicalAction,ShowResults,ConfirmHome,CancelHome}
    [DisallowMultipleComponent]
    public sealed class DclUiAction : MonoBehaviour
    {
        public DclUiCommand command;
        public int argument;
        public Button button;
        public TMP_Text caption;
        DclProcedureUi owner;
        DclButtonFeedback feedback;
        Tween pendingClick;
        void Awake(){owner=GetComponentInParent<DclProcedureUi>();feedback=GetComponent<DclButtonFeedback>();if(!button)button=GetComponent<Button>();if(button)button.onClick.AddListener(Invoke);}
        void Invoke()
        {
            if(!owner||pendingClick!=null)return;
            if(!feedback){owner.Act(command,argument);return;}
            // Let the click compression/pop show before a navigation button hides itself.
            pendingClick=DOVirtual.DelayedCall(DclButtonFeedback.ClickPreviewSeconds,()=>{pendingClick=null;if(owner)owner.Act(command,argument);},true);
        }
        void OnDisable(){pendingClick?.Kill();pendingClick=null;}
        void OnDestroy(){pendingClick?.Kill();if(button)button.onClick.RemoveListener(Invoke);}
        public void SetBaseColor(Color color){if(!feedback)feedback=GetComponent<DclButtonFeedback>();if(feedback)feedback.SetBaseColor(color);else if(button&&button.image)button.image.color=color;}
        public void Press(){if(isActiveAndEnabled&&button&&button.IsInteractable())button.onClick.Invoke();}
        public void SetInteractable(bool active){button.interactable=active;if(caption)caption.alpha=active?1:0.38f;}
    }
}
