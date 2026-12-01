using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using TMPro;
namespace Surgery
{
    public sealed class DclUiAudio : MonoBehaviour
    {
        public AudioMixer mixer;
        public AudioMixerGroup sfxGroup;
        public AudioSource bgm,click;
        [Header("Approved audio; empty overrides use the DCL sound library")]
        public SoundSO bgmSound,clickSound;
        public DclSoundLibrary library;
        public Slider[] sliders;
        public TMP_Text[] values;
        static readonly string[] channels={"MasterVolume","BgmVolume","SfxVolume"};
        bool started,clinical;
        DclSoundLibrary Library=>library?library:DclAudio.Library;
        void Awake(){for(int i=0;i<sliders.Length;i++){int index=i;sliders[i].SetValueWithoutNotify(PlayerPrefs.GetFloat("Dcl.Audio."+channels[i],i==0?0.85f:0.65f));sliders[i].onValueChanged.AddListener(value=>SetVolume(index,value));}}
        void Start()
        {
            Apply();
            if(!library)library=DclAudio.Library;
            if(library){if(!bgmSound)bgmSound=library.mainMenuBgm;if(!clickSound)clickSound=library.uiClick;}
            started=true;SetClinical(clinical);
        }
        public void Apply(){for(int i=0;i<sliders.Length;i++)ApplyChannel(i,sliders[i].value);}
        void ApplyChannel(int i,float value){if(mixer)mixer.SetFloat(channels[i],value<=0.0001f?-80:20*Mathf.Log10(value));if(values!=null&&i<values.Length&&values[i])values[i].text=Mathf.RoundToInt(value*100)+"%";}
        public void SetVolume(int channel,float value){value=Mathf.Clamp01(value);ApplyChannel(channel,value);PlayerPrefs.SetFloat("Dcl.Audio."+channels[channel],value);}
        public void Click()
        {
            var sound=clickSound?clickSound:Library?Library.uiClick:null;
            if(sound){DclAudio.Play(sound);return;}
            if(Library)return;
            if(click&&click.clip)click.PlayOneShot(click.clip);
        }
        public void Hover(){if(Library)DclAudio.Play(Library.uiHover);}
        public void QuizResult(bool passed){if(Library)DclAudio.Play(passed?Library.quizCorrect:Library.quizIncorrect);}
        public void Command(DclUiCommand command)
        {
            if(!Library){Click();return;}
            switch(command)
            {
                case DclUiCommand.MainMenu:case DclUiCommand.PopupBack:case DclUiCommand.CancelHome:
                case DclUiCommand.BookPrevious:case DclUiCommand.QuizPrevious:
                    DclAudio.Play(Library.uiBack);break;
                case DclUiCommand.StartProcedure:case DclUiCommand.PopupContinue:case DclUiCommand.ConfirmHome:
                    DclAudio.Play(Library.uiConfirm);break;
                default:Click();break;
            }
        }
        public void SetClinical(bool value)
        {
            clinical=value;if(!started)return;
            if(bgmSound)
            {
                if(bgm)bgm.Stop();
                if(value){if(SoundManager.Instance)SoundManager.Instance.StopBgm();}
                else DclAudio.Play(bgmSound);
                return;
            }
            if(bgm&&bgm.clip){if(value)bgm.Stop();else if(!bgm.isPlaying)bgm.Play();}
        }
        void OnApplicationPause(bool paused){if(paused)PlayerPrefs.Save();}
        void OnApplicationQuit(){PlayerPrefs.Save();}
    }
}
