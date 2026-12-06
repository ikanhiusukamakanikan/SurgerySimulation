using UnityEngine;
using UnityEngine.UI;

namespace Surgery
{
    /// <summary>Illustrative, rate-matched traces drawn in one UI mesh; no textures or spawned segments.</summary>
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class DclMonitorWaveform : MaskableGraphic
    {
        public enum Signal { Ecg, Pleth, Respiration }
        public Signal signal;
        [Min(1)] public float rate = 72;
        [Range(2, 12)] public float windowSeconds = 6;
        [Range(128, 1024)] public int samples = 640;
        [Range(1, 4)] public float lineWidth = 2.2f;
        public Color gridColor = new Color(1, 1, 1, .045f);
        public float ElapsedSeconds { get; private set; }
        float nextRedraw;
        bool sharedRespiration;
        double respiratoryCycles;
        float inspirationFraction=.4f;
        public double RespiratoryCycles=>respiratoryCycles;

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
        }

        public void SetTime(float seconds, float beatsPerMinute)
        {
            sharedRespiration=false;
            rate = Mathf.Max(1, beatsPerMinute);
            ElapsedSeconds = seconds;
            if (Time.unscaledTime < nextRedraw) return;
            nextRedraw = Time.unscaledTime + 1f / 30;
            SetVerticesDirty();
        }
        public void SetRespiration(double cycles,float breathsPerMinute,float inspiration)
        {
            sharedRespiration=true;respiratoryCycles=cycles;inspirationFraction=Mathf.Clamp(inspiration,.2f,.7f);
            rate=Mathf.Max(0,breathsPerMinute);
            ElapsedSeconds=rate>0?(float)(cycles*60/rate):0;
            if(Time.unscaledTime<nextRedraw)return;
            nextRedraw=Time.unscaledTime+1f/30;SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 0 || r.height <= 0) return;
            for (float x = r.xMin; x <= r.xMax; x += 24)
                Segment(mesh, new Vector2(x, r.yMin), new Vector2(x, r.yMax), .7f, gridColor);
            for (float y = r.yMin; y <= r.yMax; y += 20)
                Segment(mesh, new Vector2(r.xMin, y), new Vector2(r.xMax, y), .7f, gridColor);

            float seconds = Application.isPlaying ? ElapsedSeconds : 3.27f;
            Vector2 previous = Point(r, 0, seconds);
            int count = Mathf.Clamp(samples, 128, 1024);
            for (int i = 1; i <= count; i++)
            {
                Vector2 current = Point(r, i / (float)count, seconds);
                Segment(mesh, previous, current, lineWidth, color);
                previous = current;
            }
        }

        Vector2 Point(Rect rect, float x, float seconds)
        {
            float time = seconds - windowSeconds + x * windowSeconds;
            float phase = Mathf.Repeat(time * rate / 60, 1);
            if(signal==Signal.Respiration&&sharedRespiration)phase=Mathf.Repeat((float)(respiratoryCycles-System.Math.Floor(respiratoryCycles))-(1-x)*windowSeconds*rate/60,1);
            float value;
            switch (signal)
            {
                case Signal.Ecg:
                    value = .10f * Bell(phase, .17f, .028f) - .16f * Bell(phase, .32f, .012f)
                        + .95f * Bell(phase, .36f, .011f) - .27f * Bell(phase, .40f, .015f)
                        + .23f * Bell(phase, .65f, .07f);
                    break;
                case Signal.Pleth:
                    value = .70f * Bell(phase, .28f, .105f) + .28f * Bell(phase, .52f, .09f)
                        + .12f * Bell(phase, .70f, .13f) - .25f;
                    break;
                default:
                    value = rate>0?.84f*(DclBreathCycle.Evaluate(phase,inspirationFraction)-.5f):0;
                    break;
            }
            float baseline = rect.center.y - (signal == Signal.Ecg ? rect.height * .15f : 0);
            return new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, x), baseline + value * rect.height * .68f);
        }

        static float Bell(float x, float mean, float width)
        {
            float delta = (x - mean) / width;
            return Mathf.Exp(-.5f * delta * delta);
        }

        static void Segment(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color tint)
        {
            Vector2 normal = new Vector2(-(end.y - start.y), end.x - start.x).normalized * (width * .5f);
            int first = mesh.currentVertCount;
            mesh.AddVert(start - normal, tint, Vector2.zero);
            mesh.AddVert(start + normal, tint, Vector2.zero);
            mesh.AddVert(end + normal, tint, Vector2.zero);
            mesh.AddVert(end - normal, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
