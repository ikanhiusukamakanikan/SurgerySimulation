using System;
using UnityEngine;
namespace Surgery
{
    [Serializable] public sealed class DclLearningPage
    {
        public string pageId;
        public DclPhase phase;
        public string titleId,titleEn;
        [TextArea(3,12)] public string bodyId,bodyEn;
        public Sprite illustration;
        public string sourceUrl;
    }
    [CreateAssetMenu(menuName="Surgery/UI/Learning Book")]
    public sealed class DclLearningBook : ScriptableObject
    {public DclLearningPage[] pages;}
}
