using UnityEngine;

namespace Surgery
{
    /// <summary>Authored injury inflow in normalized units. Particle rendering never changes the ledger.</summary>
    public sealed class DclHemorrhage
    {
        readonly CavityBloodReservoir reservoir;
        readonly DclTraumaAnatomy anatomy;
        readonly DclPackingSystem packing;
        readonly DclScenarioProfile profile;
        readonly ParticleSystem[] particles=new ParticleSystem[4];
        readonly Transform frame;
        public float LiverFraction {get;private set;}=1;
        public float TotalRate {get;private set;}
        public float Generated=>reservoir.Added;
        public DclHemorrhage(CavityBloodReservoir liquid,DclTraumaAnatomy structures,DclPackingSystem pads,DclArt art,DclScenarioProfile settings,Transform parent)
        {
            reservoir=liquid;anatomy=structures;packing=pads;profile=settings;frame=parent;
            var mesh=art.Own(new Mesh{name="Low-poly blood drop"});mesh.vertices=new[]{Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back};
            mesh.triangles=new[]{0,4,3,0,3,5,0,5,2,0,2,4,1,3,4,1,5,3,1,2,5,1,4,2};mesh.RecalculateNormals();
            for(int i=0;i<4;i++)
            {
                var go=new GameObject("Authored injury flow "+i);go.transform.SetParent(parent,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;main.loop=true;main.playOnAwake=false;main.maxParticles=32;main.startLifetime=0.25f;main.startSpeed=0.06f;main.startSize=0.002f;main.gravityModifier=0.25f;main.simulationSpace=ParticleSystemSimulationSpace.World;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=8;shape.radius=0.003f;var emission=ps.emission;emission.rateOverTime=0;
                var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=mesh;renderer.sharedMaterial=art.blood;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;particles[i]=ps;
            }
        }
        public void Tick(float dt,bool visible,bool phaseTwo,bool clamped)
        {
            if(packing.CompressionEffective)
            {
                LiverFraction=TotalRate=0;
                foreach(var ps in particles)if(ps&&!ps.isStopped)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }
            LiverFraction=clamped?0.015f:Mathf.Lerp(1,0.35f,packing.Effectiveness(0));TotalRate=0;
            for(int i=0;i<4;i++)
            {
                float fraction=i==0?LiverFraction:Mathf.Lerp(1,0.02f,packing.Effectiveness(i));
                float rate=(phaseTwo?profile.initialBleedRate:profile.activeBleedRate)*(i==0?1:0.4f)*fraction;
                var source=i==0?anatomy.LiverWound:anatomy.Regions[i];var p=frame.InverseTransformPoint(source.position);
                var ps=particles[i];ps.transform.SetPositionAndRotation(source.position,Quaternion.LookRotation(-frame.up,frame.forward));
                var emission=ps.emission;emission.rateOverTime=visible?Mathf.Lerp(0,14,fraction)*(phaseTwo?0.3f:1):0;
                if(visible&&dt>0){reservoir.AddBlood(p,rate*dt);TotalRate+=rate;if(!ps.isPlaying)ps.Play();}
                else if(ps.isPlaying)ps.Pause();
            }
        }
        public void Reset(){TotalRate=0;LiverFraction=1;foreach(var ps in particles)if(ps)ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
    }
}
