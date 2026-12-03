using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    /// <summary>Solid visible anatomy, with the same access window as the abdominal-wall shader.</summary>
    public sealed class DclPatientColliders : IDisposable
    {
        sealed class Binding
        {
            public MeshCollider collider;
            public Mesh original,window;
            public bool owned,enabled,trigger;
            public float contactOffset;
        }
        readonly List<Binding> bindings=new List<Binding>();
        public int Count=>bindings.Count;

        public DclPatientColliders(Transform patient,AbdominalAccessController access,ICollection<MeshRenderer> maskedWalls)
        {
            var windowMin=new Vector3(-access.HalfWidth+0.0004f,-access.Depth+0.005f,-access.HalfLength-0.015f+0.0004f);
            var windowMax=new Vector3(access.HalfWidth-0.0004f,0.4f,access.HalfLength+0.015f-0.0004f);
            foreach(var filter in patient.GetComponentsInChildren<MeshFilter>(false))
            {
                var renderer=filter.GetComponent<MeshRenderer>();var mesh=filter.sharedMesh;
                if(!renderer||!renderer.enabled||!mesh||mesh.vertexCount<3||filter.transform.IsChildOf(access.Frame))continue;
                bool nerve=false;foreach(var material in renderer.sharedMaterials)if(material&&material.name.StartsWith("Nerve",StringComparison.OrdinalIgnoreCase))nerve=true;
                if(nerve||filter.name.IndexOf("nerve",StringComparison.OrdinalIgnoreCase)>=0)continue;
                bool wall=maskedWalls.Contains(renderer);
                if(!wall&&!IsMainAnatomy(filter.name,renderer.sharedMaterials))continue;
                // The patient mesh importer already enables Read/Write for surgical anatomy.
                if(!mesh.isReadable)continue;
                var collider=filter.GetComponent<MeshCollider>();bool owned=!collider;
                if(!collider)collider=filter.gameObject.AddComponent<MeshCollider>();
                var binding=new Binding{collider=collider,original=owned?mesh:collider.sharedMesh,owned=owned,enabled=collider.enabled,trigger=collider.isTrigger,contactOffset=collider.contactOffset};
                if(wall)binding.window=RemoveWindow(mesh,filter.transform,access.Frame,windowMin,windowMax);
                bindings.Add(binding);collider.isTrigger=false;collider.contactOffset=0.0005f;
                var solid=wall?binding.window:mesh;collider.sharedMesh=solid&&solid.vertexCount>=3?solid:null;collider.enabled=collider.sharedMesh;
            }
        }
        public static bool IsMainAnatomy(string name,Material[] materials)
        {
            string n=name.ToLowerInvariant();
            if(n.EndsWith(".j",StringComparison.Ordinal)||n.EndsWith(".t",StringComparison.Ordinal)||n.Contains("nerve")||n.Contains("arter")||n.Contains("vein")||n.Contains("duct")||n.Contains("tract"))return false;
            foreach(var material in materials)
            {
                if(!material)continue;string m=material.name;
                if(DclArt.IsSkin(material)||m.StartsWith("Lung",StringComparison.OrdinalIgnoreCase)||m.Equals("Intestine",StringComparison.OrdinalIgnoreCase)||m.StartsWith("Myocard",StringComparison.OrdinalIgnoreCase))return true;
            }
            return n=="liver"||n=="spleen"||n=="stomach"||n=="duodenum"||n=="jejunum"||n=="ileum"||n.Contains("colon")||n=="pancreas"||n=="gallbladder"||n=="urinary bladder"||n=="rectum"||n=="caecum"||n=="cecum"||n=="oesophagus"||n=="esophagus"||n=="heart"||n.StartsWith("kidney",StringComparison.Ordinal)||n.StartsWith("suprarenal gland",StringComparison.Ordinal)||n=="left atrium"||n=="right atrium"||n=="left ventricle"||n=="right ventricle";
        }
        public void SetWindow(bool active)
        {
            foreach(var binding in bindings)if(binding.collider&&binding.window)
            {var solid=active?binding.window:binding.original;binding.collider.sharedMesh=solid&&solid.vertexCount>=3?solid:null;binding.collider.enabled=binding.collider.sharedMesh;}
        }
        public void Dispose()
        {
            foreach(var binding in bindings)
            {
                if(binding.collider)
                {
                    if(binding.owned){binding.collider.enabled=false;UnityEngine.Object.Destroy(binding.collider);}
                    else{binding.collider.sharedMesh=binding.original;binding.collider.enabled=binding.enabled;binding.collider.isTrigger=binding.trigger;binding.collider.contactOffset=binding.contactOffset;}
                }
                if(binding.window)UnityEngine.Object.Destroy(binding.window);
            }
            bindings.Clear();
        }

        // Split triangles at the six window planes. Keeping every outside polygon
        // preserves the actual curved skin; dropping intersecting triangles would
        // leave oversized holes along the surgical boundary.
        public static Mesh RemoveWindow(Mesh source,Transform surface,Transform frame,Vector3 min,Vector3 max)
        {
            var vertices=new List<Vector3>(source.vertices);var triangles=source.triangles;var output=new List<int>(triangles.Length);
            var local=new Vector3[vertices.Count];var toFrame=frame.worldToLocalMatrix*surface.localToWorldMatrix;
            var toSurface=toFrame.inverse;for(int i=0;i<local.Length;i++)local[i]=toFrame.MultiplyPoint3x4(vertices[i]);
            var polygon=new List<Vector3>(9);var inside=new List<Vector3>(9);var outside=new List<Vector3>(9);
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i],b=triangles[i+1],c=triangles[i+2];bool disjoint=false;
                for(int axis=0;axis<3;axis++)
                    if(Mathf.Max(local[a][axis],local[b][axis],local[c][axis])<=min[axis]||Mathf.Min(local[a][axis],local[b][axis],local[c][axis])>=max[axis]){disjoint=true;break;}
                if(disjoint){output.Add(a);output.Add(b);output.Add(c);continue;}
                polygon.Clear();polygon.Add(local[a]);polygon.Add(local[b]);polygon.Add(local[c]);
                for(int face=0;face<6&&polygon.Count>=3;face++)
                {
                    int axis=face/2;float sign=face%2==0?1:-1;float limit=sign>0?max[axis]:-min[axis];
                    inside.Clear();outside.Clear();var previous=polygon[polygon.Count-1];float dp=previous[axis]*sign-limit;
                    foreach(var current in polygon)
                    {
                        float dc=current[axis]*sign-limit;
                        if((dp<=0)!=(dc<=0)){var point=Vector3.LerpUnclamped(previous,current,dp/(dp-dc));inside.Add(point);outside.Add(point);}
                        if(dc<=0)inside.Add(current);else outside.Add(current);previous=current;dp=dc;
                    }
                    if(outside.Count>=3)
                    {
                        int start=vertices.Count;foreach(var point in outside)vertices.Add(toSurface.MultiplyPoint3x4(point));
                        for(int corner=1;corner<outside.Count-1;corner++){output.Add(start);output.Add(start+corner);output.Add(start+corner+1);}
                    }
                    var swap=polygon;polygon=inside;inside=swap;
                }
            }
            // A completely hidden wall has no collider; Unity cannot cook an empty mesh.
            if(output.Count==0)return new Mesh{name=source.name+" collision outside access window"};
            var result=new Mesh{name=source.name+" collision outside access window",indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            result.SetVertices(vertices);result.SetTriangles(output,0);result.RecalculateBounds();return result;
        }
    }
}
