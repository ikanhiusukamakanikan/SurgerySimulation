using UnityEngine;

namespace Surgery
{
    public sealed class DclGuidance
    {
        readonly DclScenarioController scenario;
        readonly Mesh mesh;
        readonly GameObject guide;
        readonly Vector3[] vertices,normals;
        readonly Color[] colors;
        readonly DclToolWaypoint arrow;
        readonly DclToolWaypoint vesselArrow;
        readonly LineRenderer[] rings=new LineRenderer[4];
        readonly Transform frame;
        public DclGuidance(DclScenarioController owner,DclArt art)
        {
            scenario=owner;frame=owner.Access.Frame;int count=owner.Evaluator.Reference.Length;
            vertices=new Vector3[count*2];normals=new Vector3[vertices.Length];colors=new Color[vertices.Length];var triangles=new int[(count-1)*6];
            for(int i=0;i<count;i++)
            {var p=owner.Evaluator.Reference[i]+Vector3.up*0.0012f;vertices[i*2]=p-Vector3.right*0.0012f;vertices[i*2+1]=p+Vector3.right*0.0012f;normals[i*2]=normals[i*2+1]=Vector3.up;
                if(i<count-1){int t=i*6,a=i*2;triangles[t]=a;triangles[t+1]=a+2;triangles[t+2]=a+1;triangles[t+3]=a+1;triangles[t+4]=a+2;triangles[t+5]=a+3;}}
            mesh=art.Own(new Mesh{name="DCL incision guidance"});mesh.vertices=vertices;mesh.normals=normals;mesh.triangles=triangles;
            guide=new GameObject("Surface midline guidance");guide.transform.SetParent(frame,false);guide.AddComponent<MeshFilter>().sharedMesh=mesh;
            var material=Resources.Load<Material>("SurgeryBlood/Blood Liquid");guide.AddComponent<MeshRenderer>().sharedMaterial=material;
            var waypoint=Resources.Load<DclToolWaypoint>("Dcl/Tool Waypoint");
            if(!waypoint)throw new System.InvalidOperationException("Missing Resources/Dcl/Tool Waypoint prefab.");
            arrow=Object.Instantiate(waypoint,frame,false);
            vesselArrow=Object.Instantiate(waypoint,frame,false);
            vesselArrow.gameObject.name="Clamp vessel waypoint";
            vesselArrow.gameObject.SetActive(false);
            for(int i=0;i<rings.Length;i++){rings[i]=DclTools.Line(frame,"Clot guidance "+i,art.cyan,0.0015f,17);rings[i].loop=true;}
        }
        public void Tick()
        {
            bool show=scenario.guidance&&!scenario.Stopped;
            guide.SetActive(show&&scenario.Phase==DclPhase.Incision);
            if(guide.activeSelf)
            {for(int i=0;i<scenario.Evaluator.Reference.Length;i++)colors[i*2]=colors[i*2+1]=scenario.Evaluator.Covered[i]?new Color(0.06f,0.85f,0.3f):new Color(0.1f,0.7f,0.9f);mesh.colors=colors;}
            Transform target=null;
            Transform vesselTarget=null;
            if(show&&scenario.Phase==DclPhase.Incision&&scenario.scalpel&&!scenario.scalpel.IsHeld)target=scenario.scalpel.transform;
            if(show&&scenario.Phase==DclPhase.Evacuation)
            {
                bool holdingClot=false;DclGrabItem remaining=null;foreach(var c in scenario.Tools.Clots){holdingClot|=c.IsHeld;if(!c.Disposed)remaining=c;}
                if(holdingClot)target=scenario.Tools.Disposal;
                else if(scenario.profile.DrainageTargetMet(scenario.Reservoir.RemainingFraction)&&remaining)target=remaining.transform;
                else if(!scenario.Tools.Suction.IsHeld)target=scenario.Tools.Suction.transform;
            }
            if(show&&scenario.Phase==DclPhase.Packing&&!scenario.Trauma.Packing.AnyHeld)
            {
                if(scenario.Trauma.Packing.UsesSupply)target=scenario.Trauma.Packing.SupplyPoint;
                else foreach(var pad in scenario.Trauma.Packing.Pads)if(pad.gameObject.activeSelf&&!pad.evidence.effective&&!pad.evidence.compression){target=pad.transform;break;}
            }
            if(show&&scenario.Phase==DclPhase.Pringle)
            {
                var trauma=scenario.Trauma;
                if(scenario.mode==DclMode.Training&&trauma.Step==DclPringleStep.LoadAndApply
                    &&trauma.Tool.VesselTarget.gameObject.activeInHierarchy)
                    vesselTarget=trauma.Tool.VesselTarget;
                if(trauma.Step==DclPringleStep.ResidualEvacuation){if(!scenario.Tools.Suction.IsHeld)target=scenario.Tools.Suction.transform;}
                else if(trauma.WaitingForApplier)target=trauma.Tool.Tray;
                else if(trauma.Step==DclPringleStep.Compression&&!trauma.Packing.AnyHeld)target=trauma.Packing.UsesSupply?trauma.Packing.SupplyPoint:trauma.Packing.Pads[trauma.Packing.Pads.Length-1].transform;
                else if((trauma.Step==DclPringleStep.LoadAndApply||trauma.Step==DclPringleStep.Remove)&&!trauma.Tool.Applier.IsHeld)target=trauma.Tool.Applier.transform;
                else if(trauma.Tool.Applier.IsHeld&&trauma.Tool.State==DclClampState.Tray)target=trauma.Tool.Clamp.transform;
                else if(trauma.Tool.Applier.IsHeld&&trauma.Step==DclPringleStep.Remove)target=trauma.Tool.Clamp.transform;
                else if(trauma.Tool.State==DclClampState.RecapturedOpen)target=trauma.Tool.Tray;
            }
            arrow.Follow(scenario,target);
            vesselArrow.gameObject.SetActive(vesselTarget!=null);
            if(vesselTarget) vesselArrow.Follow(scenario,vesselTarget);
            for(int i=0;i<rings.Length;i++)
            {
                var c=scenario.Tools.Clots[i];rings[i].enabled=show&&scenario.Phase==DclPhase.Evacuation&&!c.Disposed&&!c.IsHeld;
                if(rings[i].enabled){var p=frame.InverseTransformPoint(c.transform.position)+Vector3.up*0.02f;for(int j=0;j<17;j++){float a=j*Mathf.PI*2/16;rings[i].SetPosition(j,p+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*0.025f);}}
            }
        }
    }
}
