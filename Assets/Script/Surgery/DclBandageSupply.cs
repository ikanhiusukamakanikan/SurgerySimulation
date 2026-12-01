using UnityEngine;

namespace Surgery
{
    // The selected supply pad becomes the issued pad, retaining the same Meta grab and pointer.
    public sealed class DclBandageSupply : MonoBehaviour
    {
        public DclPackingSystem packing;
        void LateUpdate(){packing?.RefreshSupply();}
    }
}
