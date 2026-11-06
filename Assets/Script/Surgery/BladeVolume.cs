using UnityEngine;

namespace Surgery
{
    /// <summary>A finite oriented kerf swept by the heel/tip of the cutting edge, in world metres.</summary>
    public struct BladeVolume
    {
        public Vector3 center, x, y, z, extents;
        public Bounds bounds;
        public Vector3 ToLocal(Vector3 p)
        {
            p -= center;
            return new Vector3(Vector3.Dot(p, x), Vector3.Dot(p, y), Vector3.Dot(p, z));
        }
        public Vector3 ToWorld(Vector3 p) => center + x * p.x + y * p.y + z * p.z;
        public Vector3 Axis(int i) => i == 0 ? x : i == 1 ? y : z;
        public float Distance(int face, Vector3 world)
        {
            int a = face / 2;
            return (face % 2 == 0 ? 1 : -1) * Vector3.Dot(world - center, Axis(a)) - extents[a];
        }
        public bool Contains(Vector3 p, float epsilon = 0.000001f)
        {
            var q = ToLocal(p);
            return Mathf.Abs(q.x) <= extents.x + epsilon && Mathf.Abs(q.y) <= extents.y + epsilon && Mathf.Abs(q.z) <= extents.z + epsilon;
        }
        public BladeVolume ReachContact(Vector3 worldPoint,float maximumReach,float padding)
        {
            var result=this;var p=ToLocal(worldPoint);
            var closest=new Vector3(Mathf.Clamp(p.x,-extents.x,extents.x),Mathf.Clamp(p.y,-extents.y,extents.y),Mathf.Clamp(p.z,-extents.z,extents.z));
            if((p-closest).sqrMagnitude>maximumReach*maximumReach)return result;
            var min=-extents;var max=extents;
            for(int i=0;i<3;i++){if(p[i]>=max[i])max[i]=p[i]+padding;else if(p[i]<=min[i])min[i]=p[i]-padding;}
            result.center=ToWorld((min+max)*0.5f);result.extents=(max-min)*0.5f;
            result.bounds=new Bounds(result.center,Vector3.zero);
            for(int i=0;i<8;i++)result.bounds.Encapsulate(result.ToWorld(new Vector3((i&1)==0?-result.extents.x:result.extents.x,(i&2)==0?-result.extents.y:result.extents.y,(i&4)==0?-result.extents.z:result.extents.z)));
            return result;
        }
        public bool TriangleContact(Vector3 a,Vector3 b,Vector3 c,Vector3[] first,Vector3[] second,out Vector3 point)
        {
            first[0]=ToLocal(a);first[1]=ToLocal(b);first[2]=ToLocal(c);int count=3;
            for(int f=0;f<6&&count>0;f++)
            {
                int axis=f/2;float sign=f%2==0?1:-1;int next=0;var previous=first[count-1];float dp=previous[axis]*sign-extents[axis];
                for(int i=0;i<count;i++)
                {
                    var current=first[i];float dc=current[axis]*sign-extents[axis];
                    if((dp<=0)!=(dc<=0))second[next++]=Vector3.LerpUnclamped(previous,current,dp/(dp-dc));
                    if(dc<=0)second[next++]=current;previous=current;dp=dc;
                }
                var swap=first;first=second;second=swap;count=next;
            }
            point=Vector3.zero;if(count==0)return false;
            for(int i=0;i<count;i++)point+=first[i];point=ToWorld(point/count);return true;
        }
        public static BladeVolume Sweep(Vector3 oldHeel, Vector3 oldTip, Vector3 heel, Vector3 tip, Vector3 bladeNormal, float kerf)
        {
            var b = new BladeVolume();
            b.x = (tip - heel).normalized;
            var travel = (heel + tip - oldHeel - oldTip) * 0.5f;
            b.y = Vector3.ProjectOnPlane(travel, b.x).normalized;
            if (b.y.sqrMagnitude < 0.5f) b.y = Vector3.Cross(bladeNormal, b.x).normalized;
            if (b.y.sqrMagnitude < 0.5f) b.y = Vector3.Cross(Mathf.Abs(b.x.y) < 0.9f ? Vector3.up : Vector3.right, b.x).normalized;
            b.z = Vector3.Cross(b.x, b.y).normalized;
            b.center = (oldHeel + oldTip + heel + tip) * 0.25f;
            Vector3 min = Vector3.one * float.PositiveInfinity, max = Vector3.one * float.NegativeInfinity;
            foreach (var p in new[] { oldHeel, oldTip, heel, tip })
            {
                var q = b.ToLocal(p);
                min = Vector3.Min(min, q); max = Vector3.Max(max, q);
            }
            b.center += b.x * ((min.x + max.x) * 0.5f) + b.y * ((min.y + max.y) * 0.5f) + b.z * ((min.z + max.z) * 0.5f);
            b.extents = (max - min) * 0.5f + new Vector3(kerf * 0.5f, kerf * 0.5f, kerf * 0.5f);
            b.bounds = new Bounds(b.center, Vector3.zero);
            for (int i = 0; i < 8; i++) b.bounds.Encapsulate(b.ToWorld(new Vector3((i & 1) == 0 ? -b.extents.x : b.extents.x, (i & 2) == 0 ? -b.extents.y : b.extents.y, (i & 4) == 0 ? -b.extents.z : b.extents.z)));
            return b;
        }
    }
}
