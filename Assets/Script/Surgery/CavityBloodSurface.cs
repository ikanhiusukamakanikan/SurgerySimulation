using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>
    /// Sparse metaball reconstruction of the current simulated particle positions.
    /// Nearby droplets merge visually; separate droplets and cleared gaps remain separate.
    /// This mesh has no independent liquid state, cavity floor, rim or authored outline.
    /// </summary>
    internal sealed class CavityBloodSurface
    {
        const float Iso=0.5f;
        readonly float spacing,kernel;
        readonly Dictionary<Vector3Int,float> density=new Dictionary<Vector3Int,float>(24000);
        readonly Dictionary<Vector3Int,Vector3> gradient=new Dictionary<Vector3Int,Vector3>(24000);
        readonly HashSet<Vector3Int> cubes=new HashSet<Vector3Int>();
        readonly Dictionary<Vector3Int,int> welded=new Dictionary<Vector3Int,int>(24000);
        readonly List<Vector3> vertices=new List<Vector3>(64000),normals=new List<Vector3>(64000);
        readonly List<int> triangles=new List<int>(64000);
        readonly Vector3Int[] corners={new Vector3Int(0,0,0),new Vector3Int(1,0,0),new Vector3Int(1,1,0),new Vector3Int(0,1,0),new Vector3Int(0,0,1),new Vector3Int(1,0,1),new Vector3Int(1,1,1),new Vector3Int(0,1,1)};
        readonly int[] tetrahedra={0,5,1,6,0,1,2,6,0,2,3,6,0,3,7,6,0,7,4,6,0,4,5,6};
        readonly Vector3[] points=new Vector3[8],outward=new Vector3[8];
        readonly float[] values=new float[8];
        readonly int[] inside=new int[4],outside=new int[4];
        Vector3[] snapshotPositions;
        float[] snapshotAmounts;
        Task pending;
        bool disposed;
        public Mesh Mesh {get;}
        public bool HasPending=>pending!=null;
        struct Vertex {public Vector3 point,normal;}
        public CavityBloodSurface(GameObject root,DclArt art,Material material,float particleRadius)
        {
            spacing=particleRadius*1.6f;kernel=particleRadius*3.1f;
            Mesh=art.Own(new Mesh{name="Reconstructed blood particle surface",indexFormat=IndexFormat.UInt32});Mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh=Mesh;
            var renderer=root.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        float Density(Vector3Int key)=>density.TryGetValue(key,out float value)?value:0;
        public void Rebuild(Vector3[] particles,float[] amounts,int count,float unitMass)
        {
            CompletePending();Build(particles,amounts,count,unitMass);Upload();
        }
        public void Poll()
        {if(!disposed&&pending!=null&&pending.IsCompleted){CompletePending();Upload();}}
        void CompletePending(){if(pending==null)return;var work=pending;pending=null;work.GetAwaiter().GetResult();}
        public bool Request(Vector3[] particles,float[] amounts,int count,float unitMass)
        {
            Poll();if(disposed||pending!=null)return false;
            if(snapshotPositions==null||snapshotPositions.Length<particles.Length){snapshotPositions=new Vector3[particles.Length];snapshotAmounts=new float[particles.Length];}
            System.Array.Copy(particles,snapshotPositions,count);System.Array.Copy(amounts,snapshotAmounts,count);
            // The worker only touches snapshots and managed geometry buffers. Unity mesh APIs
            // stay on the main thread so reconstruction does not stall clinical input frames.
            pending=Task.Run(()=>Build(snapshotPositions,snapshotAmounts,count,unitMass));return true;
        }
        public void Dispose(){disposed=true;CompletePending();}
        void Build(Vector3[] particles,float[] amounts,int count,float unitMass)
        {
            density.Clear();gradient.Clear();cubes.Clear();welded.Clear();vertices.Clear();normals.Clear();triangles.Clear();
            for(int i=0;i<count;i++)
            {
                var position=particles[i];float radius=kernel*Mathf.Pow(Mathf.Clamp01(amounts[i]/unitMass),1f/3);
                int x0=Mathf.FloorToInt((position.x-radius)/spacing),x1=Mathf.CeilToInt((position.x+radius)/spacing);
                int y0=Mathf.FloorToInt((position.y-radius)/spacing),y1=Mathf.CeilToInt((position.y+radius)/spacing);
                int z0=Mathf.FloorToInt((position.z-radius)/spacing),z1=Mathf.CeilToInt((position.z+radius)/spacing);
                for(int z=z0;z<=z1;z++)for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
                {
                    var key=new Vector3Int(x,y,z);var point=(Vector3)key*spacing;float q=1-(point-position).sqrMagnitude/(radius*radius);
                    if(q<=0)continue;density.TryGetValue(key,out float old);density[key]=old+q*q*q;
                }
            }
            foreach(var item in density)
            {
                var p=item.Key;
                gradient[p]=-new Vector3(Density(p+Vector3Int.right)-Density(p-Vector3Int.right),Density(p+Vector3Int.up)-Density(p-Vector3Int.up),Density(p+new Vector3Int(0,0,1))-Density(p-new Vector3Int(0,0,1)));
                if(item.Value<Iso)continue;
                for(int z=-1;z<=0;z++)for(int y=-1;y<=0;y++)for(int x=-1;x<=0;x++)cubes.Add(p+new Vector3Int(x,y,z));
            }
            foreach(var cube in cubes)
            {
                for(int i=0;i<8;i++)
                {
                    var key=cube+corners[i];points[i]=(Vector3)key*spacing;values[i]=Density(key);
                    outward[i]=gradient.TryGetValue(key,out var normal)?normal:Vector3.zero;
                }
                for(int t=0;t<tetrahedra.Length;t+=4)
                {
                    int n=0,m=0;
                    for(int v=0;v<4;v++){int c=tetrahedra[t+v];if(values[c]>=Iso)inside[n++]=c;else outside[m++]=c;}
                    if(n==0||n==4)continue;
                    if(n==1)AddTriangle(Edge(inside[0],outside[0]),Edge(inside[0],outside[1]),Edge(inside[0],outside[2]));
                    else if(n==3)AddTriangle(Edge(outside[0],inside[0]),Edge(outside[0],inside[1]),Edge(outside[0],inside[2]));
                    else
                    {
                        var a=Edge(inside[0],outside[0]);var b=Edge(inside[0],outside[1]);var c=Edge(inside[1],outside[0]);var d=Edge(inside[1],outside[1]);
                        AddTriangle(a,b,c);AddTriangle(b,d,c);
                    }
                }
            }
        }
        void Upload(){Mesh.Clear();Mesh.SetVertices(vertices);Mesh.SetNormals(normals);Mesh.SetTriangles(triangles,0);Mesh.RecalculateBounds();}
        Vertex Edge(int a,int b)
        {
            float t=(Iso-values[a])/(values[b]-values[a]);
            return new Vertex{point=Vector3.LerpUnclamped(points[a],points[b],t),normal=Vector3.LerpUnclamped(outward[a],outward[b],t).normalized};
        }
        void AddTriangle(Vertex a,Vertex b,Vertex c)
        {
            var cross=Vector3.Cross(b.point-a.point,c.point-a.point);
            if(cross.sqrMagnitude<1e-18f)return;
            if(Vector3.Dot(cross,a.normal+b.normal+c.normal)<0){var swap=b;b=c;c=swap;}
            int ia=Weld(a),ib=Weld(b),ic=Weld(c);if(ia==ib||ib==ic||ia==ic)return;
            triangles.Add(ia);triangles.Add(ib);triangles.Add(ic);
        }
        int Weld(Vertex vertex)
        {
            var key=Vector3Int.RoundToInt(vertex.point/(spacing*0.001f));
            if(welded.TryGetValue(key,out int index))return index;
            index=vertices.Count;welded.Add(key,index);vertices.Add(vertex.point);normals.Add(vertex.normal);return index;
        }
    }
}
