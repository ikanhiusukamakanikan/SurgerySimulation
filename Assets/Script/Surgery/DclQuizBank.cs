using UnityEngine;
namespace Surgery
{
    [CreateAssetMenu(menuName="Surgery/UI/Quiz Bank")]
    public sealed class DclQuizBank : ScriptableObject
    {
        public DclQuizQuestion[] questions;
        [Min(1)] public int questionCount=10;
        [Range(0,100)] public int passingPercent=80;
    }
    /// <summary>Transient answers only. Never serialized to a session report or preferences.</summary>
    public sealed class DclQuizAttempt
    {
        public DclQuizQuestion[] Questions {get;private set;}
        public int[] Answers {get;private set;}
        public int Index {get;set;}
        public bool Submitted {get;private set;}
        public int Correct {get;private set;}
        public float Percent=>Questions.Length==0?0:100f*Correct/Questions.Length;
        public bool AllAnswered {get {foreach(int a in Answers)if(a<0)return false;return true;}}
        public DclQuizAttempt(DclQuizBank bank)
        {
            var valid=new System.Collections.Generic.List<DclQuizQuestion>();
            if(bank&&bank.questions!=null)foreach(var q in bank.questions)if(q&&q.Valid&&!valid.Contains(q))valid.Add(q);
            int count=Mathf.Min(bank?bank.questionCount:0,valid.Count);Questions=new DclQuizQuestion[count];Answers=new int[count];
            for(int i=0;i<count;i++){Questions[i]=valid[i];Answers[i]=-1;}
        }
        public void Choose(int value){if(!Submitted&&Index>=0&&Index<Answers.Length&&value>=0&&value<4)Answers[Index]=value;}
        public bool Submit(){if(Questions.Length==0||!AllAnswered)return false;Correct=0;for(int i=0;i<Questions.Length;i++)if(Answers[i]==Questions[i].correctAnswer)Correct++;Submitted=true;return true;}
        public void Clear(){System.Array.Clear(Answers,0,Answers.Length);Answers=System.Array.Empty<int>();Questions=System.Array.Empty<DclQuizQuestion>();Index=Correct=0;Submitted=false;}
    }
}
