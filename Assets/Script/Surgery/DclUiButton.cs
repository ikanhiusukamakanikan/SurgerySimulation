using UnityEngine;
using UnityEngine.UI;

namespace Surgery
{
    [AddComponentMenu("")]
    public sealed class DclUiButton : MonoBehaviour
    {
        public DclScenarioController scenario;
        public int action;
        public Text label;
        float lastPress=-1;
        public void Press(){if(scenario&&isActiveAndEnabled&&Time.unscaledTime-lastPress>0.3f){lastPress=Time.unscaledTime;scenario.HandleAction(action);}}
    }
}
