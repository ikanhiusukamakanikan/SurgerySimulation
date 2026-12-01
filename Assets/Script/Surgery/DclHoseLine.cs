using UnityEngine;

namespace Surgery
{
    /// <summary>Display-only hose curve. No gravity, collisions, stored velocity or forces on its anchors.</summary>
    public sealed class DclHoseLine : MonoBehaviour
    {
        public Transform start,end;
        LineRenderer line;
        Vector3[] points;
        float sag;
        public LineRenderer Line=>line;
        public int PointCount=>points?.Length??0;
        public Vector3 GetPoint(int index)=>points[index];
        public void Initialize(Transform a,Transform b,Material material,float radius,int segments,float slack)
        {
            start=a;end=b;sag=Mathf.Max(0,slack)*.6f;points=new Vector3[Mathf.Clamp(segments,12,64)+1];
            line=DclTools.Line(transform,name+" line",material,Mathf.Clamp(radius,.002f,.012f)*2,points.Length);
            line.useWorldSpace=true;line.startColor=line.endColor=Color.white;line.numCornerVertices=2;
            Refresh();
        }
        public void Refresh()
        {
            if(!line||!start||!end)return;
            for(int i=0;i<points.Length;i++)
            {float t=i/(float)(points.Length-1);points[i]=Vector3.Lerp(start.position,end.position,t)+Vector3.down*(Mathf.Sin(t*Mathf.PI)*sag);}
            // Assign exact endpoints; avoid even the tiny floating-point sine offset at PI.
            points[0]=start.position;points[points.Length-1]=end.position;line.SetPositions(points);
        }
        void LateUpdate()=>Refresh();
        public void Release()=>Destroy(gameObject);
    }
}
