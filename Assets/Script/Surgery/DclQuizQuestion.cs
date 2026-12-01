using UnityEngine;
namespace Surgery
{
    [CreateAssetMenu(menuName="Surgery/UI/Quiz Question")]
    public sealed class DclQuizQuestion : ScriptableObject
    {
        public string questionId;
        [TextArea(2,6)] public string questionIdText,questionEnText;
        public string[] answersId=new string[4],answersEn=new string[4];
        [Range(0,3)] public int correctAnswer;
        [TextArea(2,6)] public string explanationId,explanationEn;
        public Sprite image;
        public string sourceUrl;
        public bool Valid=>answersId!=null&&answersEn!=null&&answersId.Length==4&&answersEn.Length==4&&correctAnswer>=0&&correctAnswer<4;
        public string Prompt(DclLanguage l)=>l==DclLanguage.Indonesian?questionIdText:questionEnText;
        public string Answer(int i,DclLanguage l)=>(l==DclLanguage.Indonesian?answersId:answersEn)[i];
        public string Explanation(DclLanguage l)=>l==DclLanguage.Indonesian?explanationId:explanationEn;
    }
}
