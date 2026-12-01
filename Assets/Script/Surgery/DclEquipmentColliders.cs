using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    internal static class DclEquipmentColliders
    {
        public static Bounds LocalBounds(MeshFilter source,Transform target)
        {
            var bounds=source.sharedMesh.bounds;var matrix=target.worldToLocalMatrix*source.transform.localToWorldMatrix;
            var result=new Bounds(matrix.MultiplyPoint3x4(bounds.center),Vector3.zero);
            for(int i=0;i<8;i++)result.Encapsulate(matrix.MultiplyPoint3x4(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            return result;
        }
        public static MeshCollider Mesh(MeshFilter source,GameObject target,DclArt art,bool convex)
        {
            if(!source.sharedMesh.isReadable)throw new System.InvalidOperationException(source.name+" needs Read/Write enabled for equipment colliders.");
            var matrix=target.transform.worldToLocalMatrix*source.transform.localToWorldMatrix;var vertices=source.sharedMesh.vertices;var indices=source.sharedMesh.triangles;
            for(int i=0;i<vertices.Length;i++)vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
            if(matrix.determinant<0)for(int i=0;i<indices.Length;i+=3){int swap=indices[i];indices[i]=indices[i+2];indices[i+2]=swap;}
            var mesh=art.Own(new Mesh{name=source.name+" equipment collision",indexFormat=vertices.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16});mesh.vertices=vertices;mesh.triangles=indices;mesh.RecalculateBounds();
            var collider=target.AddComponent<MeshCollider>();collider.sharedMesh=mesh;collider.convex=convex;collider.contactOffset=0.0005f;return collider;
        }
        public static int UpAxis(Transform target,out float sign)
        {
            var up=target.InverseTransformDirection(Vector3.up);int axis=Mathf.Abs(up.x)>Mathf.Abs(up.y)?0:1;if(Mathf.Abs(up.z)>Mathf.Abs(up[axis]))axis=2;sign=Mathf.Sign(up[axis]);return axis;
        }
        public static void Bowl(GameObject body,Bounds bounds,int axis,float sign,DclArt art)
        {
            const int Sides=24;const float Thickness=0.003f;int x=(axis+1)%3,z=(axis+2)%3;
            float bottom=bounds.center[axis]*sign-bounds.extents[axis],top=bottom+bounds.size[axis];
            Vector3 Point(float angle,float scale,float height,float inset)
            {
                var p=bounds.center;p[axis]=height*sign;p[x]+=Mathf.Cos(angle)*Mathf.Max(Thickness,bounds.extents[x]*scale-inset);p[z]+=Mathf.Sin(angle)*Mathf.Max(Thickness,bounds.extents[z]*scale-inset);return p;
            }
            var disk=new Vector3[Sides*2];var diskTriangles=new System.Collections.Generic.List<int>();
            for(int i=0;i<Sides;i++)
            {
                float angle=i*Mathf.PI*2/Sides;disk[i]=Point(angle,0.68f,bottom,0);disk[i+Sides]=Point(angle,0.68f,bottom+Thickness,0);
                int next=(i+1)%Sides;diskTriangles.AddRange(new[]{i,next,i+Sides,next,next+Sides,i+Sides});
                if(i>0&&i<Sides-1)diskTriangles.AddRange(new[]{0,i+1,i,Sides,Sides+i,Sides+i+1});
            }
            Hull("Bowl floor",body.transform,disk,diskTriangles.ToArray(),art,sign<0);
            int[] faces={0,1,2,3,4,7,6,5,0,4,5,1,3,2,6,7,0,3,7,4,1,5,6,2};
            for(int i=0;i<Sides;i++)
            {
                float a=i*Mathf.PI*2/Sides,b=(i+1)*Mathf.PI*2/Sides;
                var v=new[]{Point(a,.68f,bottom,0),Point(b,.68f,bottom,0),Point(b,1,top,0),Point(a,1,top,0),Point(a,.68f,bottom+Thickness,Thickness),Point(b,.68f,bottom+Thickness,Thickness),Point(b,1,top,Thickness),Point(a,1,top,Thickness)};
                var triangles=new int[36];var centre=Vector3.zero;foreach(var p in v)centre+=p/8;
                for(int f=0;f<6;f++)
                {
                    int a0=faces[f*4],a1=faces[f*4+1],a2=faces[f*4+2],a3=faces[f*4+3];
                    bool flip=Vector3.Dot(Vector3.Cross(v[a1]-v[a0],v[a2]-v[a0]),(v[a0]+v[a1]+v[a2])/3-centre)<0;
                    int n=f*6;triangles[n]=a0;triangles[n+1]=flip?a2:a1;triangles[n+2]=flip?a1:a2;triangles[n+3]=a0;triangles[n+4]=flip?a3:a2;triangles[n+5]=flip?a2:a3;
                }
                Hull("Bowl wall "+i,body.transform,v,triangles,art,false);
            }
        }
        static void Hull(string name,Transform parent,Vector3[] vertices,int[] indices,DclArt art,bool flip)
        {
            if(flip)for(int i=0;i<indices.Length;i+=3){int swap=indices[i];indices[i]=indices[i+2];indices[i+2]=swap;}
            var mesh=art.Own(new Mesh{name=name});mesh.vertices=vertices;mesh.triangles=indices;mesh.RecalculateBounds();
            var go=new GameObject(name);go.transform.SetParent(parent,false);var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=mesh;collider.convex=true;collider.contactOffset=0.0005f;
        }
    }
}
