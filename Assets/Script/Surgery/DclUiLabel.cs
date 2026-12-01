using TMPro;
using UnityEngine;
namespace Surgery
{
    public sealed class DclUiLabel : MonoBehaviour
    {
        public TMP_Text label;
        [TextArea] public string indonesian,english;
        public void Apply(DclLanguage language){if(label)label.text=language==DclLanguage.Indonesian?indonesian:english;}
    }
}
