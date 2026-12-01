using System.Collections.Generic;
using UnityEngine;

namespace Surgery
{
    /// <summary>Cached collision heights of the exposed anatomy, including omentum. No artificial liquid container.</summary>
    internal sealed class CavityBloodAnatomy
    {
        const int Across=128,Along=256;
        readonly AbdominalAccessController access;
        readonly float[] heights=new float[(Across+1)*(Along+1)];
        readonly Vector3[] normals=new Vector3[(Across+1)*(Along+1)];
        readonly bool[] tissue=new bool[(Across+1)*(Along+1)];
        readonly int[] versions=new int[(Across+1)*(Along+1)];
        readonly List<Matrix4x4> poses=new List<Matrix4x4>();
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly List<bool> enabledStates=new List<bool>();
        readonly List<Vector3> seeds=new List<Vector3>();
        int version=1;
        float rayTop=0.1f;
        public IReadOnlyList<Vector3> Seeds=>seeds;
        public CavityBloodAnatomy(AbdominalAccessController geometry){access=geometry;}
        IReadOnlyList<MeshCollider> Surfaces=>access.BloodSurfaces.Count>0?access.BloodSurfaces:access.ProtectedOrgans;

        public void RefreshMovingAnatomy()
        {
            var surfaces=Surfaces;bool changed=poses.Count!=surfaces.Count;
            if(changed){poses.Clear();meshes.Clear();enabledStates.Clear();foreach(var c in surfaces){poses.Add(c?c.transform.localToWorldMatrix:Matrix4x4.identity);meshes.Add(c?c.sharedMesh:null);enabledStates.Add(c&&c.enabled&&c.gameObject.activeInHierarchy);}}
            for(int i=0;i<surfaces.Count;i++)
            {
                var c=surfaces[i];var pose=c?c.transform.localToWorldMatrix:Matrix4x4.identity;var mesh=c?c.sharedMesh:null;
                bool enabled=c&&c.enabled&&c.gameObject.activeInHierarchy;
                if(pose!=poses[i]||mesh!=meshes[i]||enabled!=enabledStates[i]){changed=true;poses[i]=pose;meshes[i]=mesh;enabledStates[i]=enabled;}
            }
            if(changed)
            {
                version++;rayTop=0.1f;
                foreach(var c in surfaces)
                {
                    if(!c||!c.enabled||!c.gameObject.activeInHierarchy)continue;var b=c.bounds;
                    for(int corner=0;corner<8;corner++)
                    {
                        var p=b.center+Vector3.Scale(b.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
                        rayTop=Mathf.Max(rayTop,access.Frame.InverseTransformPoint(p).y+0.02f);
                    }
                }
            }
        }
        public void PrepareSeeds()
        {
            RefreshMovingAnatomy();seeds.Clear();
            for(int z=2;z<Along;z+=3)for(int x=2;x<Across;x+=3)
            {
                var point=Coordinate(x,z);float ellipse=Mathf.Pow((point.x-access.GuideX(point.z))/access.OpenHalfWidth,2)+Mathf.Pow(point.z/access.HalfLength,2);
                if(ellipse>0.78f)continue;
                int i=Read(x,z);
                if(tissue[i]&&normals[i].y>0.35f)seeds.Add(new Vector3(point.x,heights[i],point.z));
            }
        }
        Vector3 Coordinate(int x,int z)=>new Vector3(Mathf.Lerp(-access.CavityHalfWidth,access.CavityHalfWidth,x/(float)Across),0,Mathf.Lerp(-access.HalfLength,access.HalfLength,z/(float)Along));
        int Read(int x,int z)
        {
            int i=z*(Across+1)+x;if(versions[i]==version)return i;versions[i]=version;
            var p=Coordinate(x,z);p.y=rayTop;
            var ray=new Ray(access.Frame.TransformPoint(p),-access.Frame.up);float best=float.PositiveInfinity;
            heights[i]=access.CavityFloor;normals[i]=Vector3.up;tissue[i]=false;
            foreach(var c in Surfaces)
            {
                if(!c||!c.enabled||!c.gameObject.activeInHierarchy||!c.Raycast(ray,out var hit,p.y-access.CavityFloor+0.02f)||hit.distance>=best)continue;
                var local=access.Frame.InverseTransformPoint(hit.point);
                best=hit.distance;heights[i]=local.y;normals[i]=access.Frame.InverseTransformDirection(hit.normal).normalized;tissue[i]=true;
                if(normals[i].y<0)normals[i]=-normals[i];
            }
            return i;
        }
        public float Sample(float x,float z,out Vector3 normal)
        {
            float gx=Mathf.Clamp01((x/access.CavityHalfWidth+1)*0.5f)*Across,gz=Mathf.Clamp01((z/access.HalfLength+1)*0.5f)*Along;
            int ix=Mathf.Min(Across-1,(int)gx),iz=Mathf.Min(Along-1,(int)gz);
            int a=Read(ix,iz),b=Read(ix+1,iz),c=Read(ix,iz+1),d=Read(ix+1,iz+1);float u=gx-ix,v=gz-iz;
            normal=Vector3.Lerp(Vector3.Lerp(normals[a],normals[b],u),Vector3.Lerp(normals[c],normals[d],u),v).normalized;
            return Mathf.Lerp(Mathf.Lerp(heights[a],heights[b],u),Mathf.Lerp(heights[c],heights[d],u),v);
        }
    }
}
