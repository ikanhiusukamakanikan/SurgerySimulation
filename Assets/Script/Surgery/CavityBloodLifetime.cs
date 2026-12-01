using System;
using UnityEngine;

namespace Surgery
{
    /// <summary>Releases the persistent particle solver buffers with the runtime visual root.</summary>
    public sealed class CavityBloodLifetime : MonoBehaviour
    {
        [NonSerialized] public Action release;
        void OnDestroy(){release?.Invoke();release=null;}
    }
}
