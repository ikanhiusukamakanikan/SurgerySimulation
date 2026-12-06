using System;
using UnityEngine;

namespace Surgery
{
    [Serializable]
    public sealed class DclBreathingSettings
    {
        public bool enabled = true;
        [Tooltip("Fraction of the illustrative cycle used for inspiration. Not a ventilator setting.")]
        [Range(.2f,.7f)] public float inspirationFraction = .4f;
        [Tooltip("Peak anterior chest displacement in world metres.")]
        [Range(0,.015f)] public float chestRise = .006f;
        [Range(0,.01f)] public float lateralExpansion = .003f;
        [Tooltip("Fractional expansion around each lung's shared pivot, not independent lobe scaling.")]
        [Range(0,.12f)] public float lungExpansion = .045f;
        [Range(0,.025f)] public float diaphragmTravel = .012f;
    }

    /// <summary>One continuous respiratory phase for the body and monitor. A rate change never resets phase.</summary>
    public sealed class DclBreathCycle
    {
        public double Cycles { get; private set; }
        public float Rate { get; private set; }
        public float Phase => (float)(Cycles - Math.Floor(Cycles));
        public void Reset() { Cycles = 0; Rate = 0; }
        public void Advance(float dt,float rate)
        {
            Rate = Mathf.Clamp(rate,0,120);
            if(dt>0&&!float.IsNaN(dt)&&!float.IsInfinity(dt))Cycles+=(double)dt*Rate/60;
        }
        public float Expansion(float inspirationFraction) => Rate>0?Evaluate(Phase,inspirationFraction):0;
        public static float Evaluate(float phase,float inspirationFraction)
        {
            float split=Mathf.Clamp(inspirationFraction,.2f,.7f);
            phase=Mathf.Repeat(phase,1);
            return phase<=split?Mathf.SmoothStep(0,1,phase/split):1-Mathf.SmoothStep(0,1,(phase-split)/(1-split));
        }
    }
}
