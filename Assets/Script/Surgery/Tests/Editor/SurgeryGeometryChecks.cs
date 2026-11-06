using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Surgery.Editor
{
    /// <summary>Deterministic geometry/limit checks, runnable without entering VR.</summary>
    public static class SurgeryGeometryChecks
    {
        static int assertions;
        static void Check(bool value,string message){assertions++;if(!value)throw new Exception("Surgery check failed: "+message);}
        static BladeVolume Box(Vector3 center,Vector3 size)=>new BladeVolume{center=center,x=Vector3.right,y=Vector3.up,z=Vector3.forward,extents=size*0.5f,bounds=new Bounds(center,size)};
        static TissueGeometry Cube()
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);var g=TissueGeometry.Read(go.GetComponent<MeshFilter>().sharedMesh);UnityEngine.Object.DestroyImmediate(go);return g;
        }
        static CutResult Cut(TissueGeometry g,BladeVolume b,out TissueGeometry next,Matrix4x4? matrix=null,int limit=50000)
        {return FiniteMeshCutter.Subtract(g,new TissueSpatialIndex(g,0),matrix??Matrix4x4.identity,b,m=>true,g.materialCount,0.01f,limit,limit,out next);}
        [MenuItem("Tools/Surgery/Run Geometry Checks")]
        public static void Run()
        {
            assertions=0;
            var cube=Cube();Check(cube.closed,"cube recognized as closed");
            int originalCount=cube.triangles.Count;
            Check(Cut(cube,Box(new Vector3(3,0,0),Vector3.one*0.1f),out var outside)==CutResult.NoIntersection&&outside==null,"finite cut ignores remote geometry");
            var volume=Box(Vector3.zero,new Vector3(2,2,0.05f));
            Check(Cut(cube,volume,out var split)==CutResult.Changed,"through-cut succeeds");
            Check(split.Components(0.000004f).Count==2,"through-cut creates exactly two connected pieces");
            Check(cube.triangles.Count==originalCount,"cut leaves original geometry untouched");
            int caps=0;
            foreach(var t in split.triangles)if(t.material==cube.materialCount){caps++;var p=(split.vertices[t.a].position+split.vertices[t.b].position+split.vertices[t.c].position)/3;var n=Vector3.Cross(split.vertices[t.b].position-split.vertices[t.a].position,split.vertices[t.c].position-split.vertices[t.a].position).normalized;Check(Vector3.Dot(n,-p)>0,"cap faces removed kerf");}
            Check(caps>0,"interior material assigned to cut faces");
            Check(Cut(cube,Box(new Vector3(0,0.48f,0),new Vector3(0.2f,0.2f,0.05f)),out var notch)==CutResult.Changed,"local incision succeeds");
            Check(notch.Components(0.000004f).Count==1,"local incision remains attached");
            Check(Cut(cube,volume,out _,limit:3)==CutResult.GeometryLimit,"geometry budget rejects transaction");
            var hard=FiniteMeshCutter.Subtract(cube,new TissueSpatialIndex(cube,0),Matrix4x4.identity,volume,m=>false,1,0,50000,50000,out var unchanged);
            Check(hard==CutResult.Uncuttable&&unchanged==null,"uncuttable material cannot be cut");
            var transform=Matrix4x4.TRS(new Vector3(2,3,4),Quaternion.Euler(17,32,8),new Vector3(1.7f,0.8f,1.2f));
            var world=BladeVolume.Sweep(transform.MultiplyPoint3x4(new Vector3(-1,-1,0)),transform.MultiplyPoint3x4(new Vector3(1,-1,0)),transform.MultiplyPoint3x4(new Vector3(-1,1,0)),transform.MultiplyPoint3x4(new Vector3(1,1,0)),transform.MultiplyVector(Vector3.forward).normalized,0.02f);
            Check(Cut(cube,world,out var transformed,transform)==CutResult.Changed&&transformed.Components(0.000004f).Count==2,"scaled and rotated meshes cut in world metres");
            var plane=new TissueGeometry{materialCount=1,closed=false};
            for(int y=0;y<=6;y++)for(int x=0;x<=6;x++){var p=new Vector3(x/6f-0.5f,0,y/6f-0.5f);plane.vertices.Add(new TissueVertex{position=p,rest=p,normal=Vector3.up,uv=new Vector2(x/6f,y/6f),tangent=new Vector4(1,0,0,1)});}
            for(int y=0;y<6;y++)for(int x=0;x<6;x++){int a=y*7+x;plane.triangles.Add(new TissueTriangle(a,a+7,a+1,0));plane.triangles.Add(new TissueTriangle(a+1,a+7,a+8,0));}
            Check(Cut(plane,Box(Vector3.zero,new Vector3(0.3f,0.1f,0.03f)),out var incision)==CutResult.Changed,"open skin shell accepts incision");
            Check(incision.Components(0.000004f).Count==1,"finite skin incision stays attached");
            foreach(var v in incision.vertices)Check(!float.IsNaN(v.position.x)&&v.uv.x>=-0.001f&&v.uv.x<=1.001f,"valid generated vertex and UV");
            // Repeat across an existing cut; protects against unbounded duplicate geometry and cap errors.
            Check(Cut(split,Box(new Vector3(0.1f,0,0.2f),new Vector3(0.03f,2,0.7f)),out var repeated)==CutResult.Changed,"repeated intersecting cut succeeds");
            Check(repeated.vertices.Count<50000,"repeated cut stays bounded");
            var contactVolume=Box(Vector3.zero,new Vector3(0.01f,0.0012f,0.01f));
            var reached=contactVolume.ReachContact(new Vector3(0,0.001f,0),0.002f,0.0006f);
            Check(reached.Contains(new Vector3(0,0.0012f,0)),"physical edge reaches slightly beyond confirmed contact");
            Check(!reached.Contains(new Vector3(0,0.01f,0)),"contact extension remains local");
            var unchangedReach=contactVolume.ReachContact(new Vector3(0,1,0),0.002f,0.0006f);
            Check(unchangedReach.center==contactVolume.center&&unchangedReach.extents==contactVolume.extents,"distant tissue cannot extend cutting volume");
            var fullSweep=Box(Vector3.zero,new Vector3(0.06f,0.0012f,0.04f));
            Check(fullSweep.TriangleContact(new Vector3(-0.002f,0,-0.002f),new Vector3(0.002f,0,-0.002f),new Vector3(0,0,0.002f),new Vector3[12],new Vector3[12],out var sweptPoint)&&fullSweep.Contains(sweptPoint),"swept interior detects triangle away from blade endpoints");
            var mirrored=Matrix4x4.TRS(new Vector3(0,2,1),Quaternion.Euler(11,24,3),new Vector3(-170,-170,-170));
            var tiny=Cube();for(int i=0;i<tiny.vertices.Count;i++){var v=tiny.vertices[i];v.position*=0.001f;v.rest=v.position;tiny.vertices[i]=v;}
            var tinyWorld=BladeVolume.Sweep(mirrored.MultiplyPoint3x4(new Vector3(-0.001f,-0.001f,0)),mirrored.MultiplyPoint3x4(new Vector3(0.001f,-0.001f,0)),mirrored.MultiplyPoint3x4(new Vector3(-0.001f,0.001f,0)),mirrored.MultiplyPoint3x4(new Vector3(0.001f,0.001f,0)),Vector3.forward,0.0012f);
            Check(Cut(tiny,tinyWorld,out var mirroredCut,mirrored)==CutResult.Changed&&mirroredCut.Components(0.00000002f).Count==2,"FBX-scale mirrored child geometry cuts correctly");
            var tube=new TissueGeometry{materialCount=1,closed=true};const int sides=16;
            for(int ring=0;ring<4;ring++)for(int i=0;i<sides;i++){float angle=2*Mathf.PI*i/sides,radius=ring<2?0.5f:0.25f;var p=new Vector3(Mathf.Cos(angle)*radius,ring%2==0?-0.5f:0.5f,Mathf.Sin(angle)*radius);tube.vertices.Add(new TissueVertex{position=p,rest=p,normal=p.normalized,uv=Vector2.zero,tangent=new Vector4(1,0,0,1)});}
            void Quad(int a,int b,int c,int d){tube.triangles.Add(new TissueTriangle(a,b,c,0));tube.triangles.Add(new TissueTriangle(a,c,d,0));}
            for(int i=0;i<sides;i++){int j=(i+1)%sides;Quad(i,j,sides+j,sides+i);Quad(2*sides+i,3*sides+i,3*sides+j,2*sides+j);Quad(i,2*sides+i,2*sides+j,j);Quad(sides+i,sides+j,3*sides+j,3*sides+i);}
            Check(Cut(tube,Box(Vector3.zero,new Vector3(2,0.04f,2)),out var hollow)==CutResult.Changed,"hollow organ cross-section cuts successfully");
            foreach(var t in hollow.triangles)if(t.material==1){var p=(hollow.vertices[t.a].position+hollow.vertices[t.b].position+hollow.vertices[t.c].position)/3;Check(new Vector2(p.x,p.z).magnitude>0.23f,"cut cap preserves hollow lumen");}
            var profile=ScriptableObject.CreateInstance<TissueProfile>();profile.cutResistance=1;Check(!profile.CanCut,"resistance 1 is explicitly uncuttable");profile.cutResistance=0.5f;Check(profile.CanCut,"skin resistance is cuttable");UnityEngine.Object.DestroyImmediate(profile);
            var host=new GameObject("Piece budget test");var system=host.AddComponent<SurgeryCuttingSystem>();system.maximumActivePieces=2;system.maximumPiecesPerSession=3;system.maximumPiecesPerTissue=1;
            Check(system.CanDetach(1,0)&&!system.CanDetach(2,0)&&!system.CanDetach(1,1)&&system.CanDetach(0,1),"piece limits permit incisions but block excess separation");UnityEngine.Object.DestroyImmediate(host);
            Directory.CreateDirectory("Library");File.WriteAllText("Library/surgery-geometry-checks.txt","PASS: "+assertions+" assertions; finite incisions, separation, caps, transformed meshes, repeated cuts, UVs, resistance and budgets.");
            Debug.Log("SURGERY GEOMETRY CHECKS PASSED: "+assertions);
        }
    }
}
