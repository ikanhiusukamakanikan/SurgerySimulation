using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Surgery
{
    [DisallowMultipleComponent,RequireComponent(typeof(Button))]
    public sealed class DclButtonFeedback : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,IPointerDownHandler,IPointerUpHandler
    {
        public Color hoverColor=new Color(0.025f,0.24f,0.52f,1);
        public Color clickColor=new Color(1f,0.7f,0.12f,1);
        public float hoverScale=1.035f;
        public const float ClickPreviewSeconds=0.12f;
        Button button;
        Graphic background;
        Graphic[] labels;
        Color[] labelColors;
        Color baseColor;
        Vector3 baseScale;
        Tween scaleTween;
        Sequence colorTween;
        readonly HashSet<int> hovering=new HashSet<int>(),pressing=new HashSet<int>();
        bool interactable;
        DclUiAudio audioSettings;
        bool Highlighted=>hovering.Count>0;

        void Awake(){Initialize();}
        void Initialize()
        {
            if(button)return;
            button=GetComponent<Button>();background=button.targetGraphic;
            audioSettings=GetComponentInParent<DclUiAudio>();
            baseScale=transform.localScale;baseColor=background?background.color:Color.white;
            var text=new List<Graphic>();
            foreach(var graphic in GetComponentsInChildren<Graphic>(true))
                if(graphic is TMP_Text||graphic is Text)text.Add(graphic);
            labels=text.ToArray();labelColors=new Color[labels.Length];
            for(int i=0;i<labels.Length;i++)labelColors[i]=labels[i].color;
            // This component owns the visual tint; keep Selectable's tint from multiplying it.
            button.transition=Selectable.Transition.None;
            if(background)background.canvasRenderer.SetColor(Color.white);
            button.onClick.AddListener(PlayClick);
        }
        void OnEnable(){if(button){interactable=button.IsInteractable();ResetVisual();}}
        void LateUpdate()
        {
            bool active=button.IsInteractable();
            if(active!=interactable){interactable=active;hovering.Clear();pressing.Clear();ResetVisual();}
        }
        public void SetBaseColor(Color value)
        {
            // Quiz selections and result tabs retain their state after hover ends.
            Initialize();
            if(baseColor==value)return;
            baseColor=value;if(hovering.Count==0&&pressing.Count==0)Tint(value,false,0.12f);
        }
        public void OnPointerEnter(PointerEventData e)
        {
            if(!button.IsInteractable()||!hovering.Add(e.pointerId)||pressing.Count!=0)return;
            if(hovering.Count==1)audioSettings?.Hover();
            Hover();
        }
        public void OnPointerExit(PointerEventData e)
        {hovering.Remove(e.pointerId);pressing.Remove(e.pointerId);if(pressing.Count==0)Hover();}
        public void OnPointerDown(PointerEventData e)
        {
            if(!button.IsInteractable())return;
            pressing.Add(e.pointerId);Scale(0.965f,0.06f,Ease.OutQuad);Tint(clickColor,true,0.06f);
        }
        public void OnPointerUp(PointerEventData e)
        {pressing.Remove(e.pointerId);if(pressing.Count==0)Hover();}
        void Hover()
        {
            if(!isActiveAndEnabled||!button.IsInteractable())return;
            Scale(Highlighted?hoverScale:1,0.14f,Ease.OutCubic);
            Tint(Highlighted?hoverColor:baseColor,false,0.12f);
        }
        void Scale(float factor,float duration,Ease ease)
        {
            scaleTween?.Kill();
            scaleTween=DOTween.To(()=>transform.localScale,v=>transform.localScale=v,baseScale*factor,duration).SetEase(ease).SetUpdate(true);
        }
        void Tint(Color color,bool darkText,float duration)
        {
            colorTween?.Kill();colorTween=DOTween.Sequence().SetUpdate(true);
            if(background)colorTween.Join(DOTween.To(()=>background.color,v=>background.color=v,color,duration));
            for(int i=0;i<labels.Length;i++)
            {
                var label=labels[i];
                var target=darkText?new Color(0.025f,0.04f,0.07f,labelColors[i].a):Highlighted?new Color(1,1,1,labelColors[i].a):labelColors[i];
                colorTween.Join(DOTween.To(()=>label.color,v=>label.color=v,target,duration));
            }
        }
        public void PlayClick()
        {
            if(!isActiveAndEnabled||!button.IsInteractable())return;
            scaleTween?.Kill();
            scaleTween=DOTween.Sequence().SetUpdate(true)
                .Append(DOTween.To(()=>transform.localScale,v=>transform.localScale=v,baseScale*0.94f,0.055f).SetEase(Ease.OutQuad))
                .Append(DOTween.To(()=>transform.localScale,v=>transform.localScale=v,baseScale*1.075f,0.09f).SetEase(Ease.OutCubic))
                .Append(DOTween.To(()=>transform.localScale,v=>transform.localScale=v,baseScale*(Highlighted?hoverScale:1),0.18f).SetEase(Ease.OutBack));
            Tint(clickColor,true,0.055f);
            colorTween.AppendInterval(0.09f).AppendCallback(()=>Tint(Highlighted?hoverColor:baseColor,false,0.18f));
        }
        void ResetVisual()
        {
            scaleTween?.Kill();colorTween?.Kill();transform.localScale=baseScale;
            if(background)background.color=interactable?baseColor:new Color(0.16f,0.18f,0.22f,baseColor.a);
            for(int i=0;i<labels.Length;i++){var c=labelColors[i];if(!interactable)c.a*=0.5f;labels[i].color=c;}
        }
        void OnDisable(){hovering.Clear();pressing.Clear();if(button)ResetVisual();}
        void OnDestroy(){scaleTween?.Kill();colorTween?.Kill();if(button)button.onClick.RemoveListener(PlayClick);}
    }
}
