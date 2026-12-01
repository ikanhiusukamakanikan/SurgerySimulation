using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Surgery.Editor
{
    public static class IncisionCuttingChecks
    {
        [MenuItem("Tools/Surgery/Run Repeated Incision Checks")]
        public static void Run()
        {
            var report=Stress();
            CheckCompaction();
            var profile=ScriptableObject.CreateInstance<DclScenarioProfile>();
            try
            {
                profile.incisionLength=0.2f;profile.GetIncisionRange(0.3f,out float start,out float end);
                if(Mathf.Abs(end-start-0.2f)>0.00001f)throw new Exception("20 cm incision range incorrect.");
                profile.incisionCenterOffset=1;profile.GetIncisionRange(0.3f,out start,out end);
                if(end>0.30001f||start<-.30001f||Mathf.Abs(end-start-0.2f)>0.00001f)throw new Exception("Offset must preserve length within the anatomy.");
                profile.incisionLength=0;profile.GetIncisionRange(0.3f,out start,out end);
                if(Mathf.Abs(end-start-0.6f)>0.00001f)throw new Exception("Full landmark span setting incorrect.");
            }
            finally{UnityEngine.Object.DestroyImmediate(profile);}
            File.WriteAllText("Library/incision-cutting-checks.txt",report+"\nPASS: configurable incision range, clamping and full-span compatibility.");
            Debug.Log("REPEATED INCISION CHECKS PASSED\n"+report);
        }
        public static void CheckCompaction()
        {
            var mesh=new TissueGeometry{materialCount=2};
            for(int triangle=0;triangle<2;triangle++)
            {
                mesh.vertices.Add(new TissueVertex{position=Vector3.zero,normal=Vector3.up});
                mesh.vertices.Add(new TissueVertex{position=Vector3.right,normal=Vector3.up});
                mesh.vertices.Add(new TissueVertex{position=Vector3.forward,normal=Vector3.up});
                mesh.triangles.Add(new TissueTriangle(triangle*3,triangle*3+1,triangle*3+2,0));
            }
            if(mesh.Compact().vertices.Count!=3)throw new Exception("Duplicate live vertices were not merged.");
            var vertex=mesh.vertices[3];vertex.uv=Vector2.one;mesh.vertices[3]=vertex;
            if(mesh.Compact().vertices.Count!=4)throw new Exception("Compaction erased a UV seam.");
            vertex.uv=Vector2.zero;vertex.normal=Vector3.down;mesh.vertices[3]=vertex;
            if(mesh.Compact().vertices.Count!=4)throw new Exception("Compaction erased a sharp normal.");
            vertex.normal=Vector3.up;vertex.position=Vector3.right*0.0005f;mesh.vertices[3]=vertex;
            if(mesh.Compact().vertices.Count!=4)throw new Exception("Compaction welded across an incision gap.");
            vertex.position=Vector3.zero;mesh.vertices[3]=vertex;
            mesh.triangles[1]=new TissueTriangle(3,4,5,1);
            if(mesh.Compact().vertices.Count!=6)throw new Exception("Compaction merged material boundaries.");
            mesh.triangles[1]=new TissueTriangle(3,4,5,0,1);
            if(mesh.Compact().vertices.Count!=6)throw new Exception("Compaction merged separate tissue islands.");
        }
        public static string Stress(Func<TissueGeometry,BladeVolume,(CutResult status,TissueGeometry next)> cutter=null)
        {
            var geometry=new TissueGeometry{materialCount=1,closed=false};const int across=16,along=80;
            for(int z=0;z<=along;z++)for(int x=0;x<=across;x++)
            {
                var point=new Vector3(-0.2f+x*0.4f/across,0,-0.25f+z*0.5f/along);
                geometry.vertices.Add(new TissueVertex{position=point,rest=point,normal=Vector3.up,uv=new Vector2(x/(float)across,z/(float)along),tangent=new Vector4(1,0,0,1)});
                if(x<across&&z<along){int i=z*(across+1)+x;geometry.triangles.Add(new TissueTriangle(i,i+across+1,i+1,0));geometry.triangles.Add(new TissueTriangle(i+1,i+across+1,i+across+2,0));}
            }
            int limit=32000,changes=0;
            var report=new StringBuilder();
            for(int stroke=0;stroke<240;stroke++)
            {
                var center=new Vector3(Mathf.Sin(stroke*0.3f)*0.001f,0,-0.19f+stroke*0.0016f);var size=new Vector3(0.0026f,0.014f,0.016f);
                var blade=new BladeVolume{center=center,x=Vector3.right,y=Vector3.up,z=Vector3.forward,extents=size*0.5f,bounds=new Bounds(center,size)};
                var status=CutResult.NoIntersection;TissueGeometry next;
                if(cutter!=null){var result=cutter(geometry,blade);status=result.status;next=result.next;}
                else status=FiniteMeshCutter.Subtract(geometry,new TissueSpatialIndex(geometry,0),Matrix4x4.identity,blade,m=>true,1,0.0015f,limit,120000,out next);
                if(status==CutResult.GeometryLimit)throw new Exception("Incision limit at stroke "+stroke+", vertices="+geometry.vertices.Count+", triangles="+geometry.triangles.Count);
                if(status==CutResult.Changed){geometry=next;changes++;}
                if(stroke%40==0)report.AppendLine("Stroke "+stroke+": "+geometry.vertices.Count+" vertices, "+geometry.triangles.Count+" triangles");
            }
            if(changes<220)throw new Exception("Repeated incision did not keep cutting: "+changes+" committed strokes.");
            report.AppendLine("PASS: 240 overlapping strokes, "+changes+" commits, final vertices="+geometry.vertices.Count+" / "+limit);
            return report.ToString();
        }
    }
}
