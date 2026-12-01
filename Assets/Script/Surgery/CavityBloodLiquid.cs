using System;
using UnityEngine;

namespace Surgery
{
    /// <summary>
    /// Conserved particles with gravity, density relaxation, cohesion, viscosity and local suction.
    /// The visual surface is reconstructed from the particles, never an authored pool/container.
    /// </summary>
    public sealed class CavityBloodLiquid : IDisposable
    {
        const float Step=1f/60;
        readonly AbdominalAccessController access;
        readonly CavityBloodReservoir owner;
        readonly CavityBloodAnatomy anatomy;
        readonly CavityBloodSurface surface;
        readonly GameObject root;
        readonly int initialCount;
        readonly float radius,smoothing,unitMass,viscosity,surfaceAdhesion,suctionReach,visualInterval;
        readonly Vector3[] positions,previous,velocities;
        readonly float[] amounts;
        readonly int[] regions;
        readonly CavityBloodParticleSolver solver;
        Vector3 suctionA,suctionB;
        float suctionRadius,suctionLife,accumulator,visualTime;
        double remaining;
        int count;
        bool visible,dirty;
        uint random=18317;
        public Mesh SurfaceMesh=>surface.Mesh;
        public int LiveDroplets=>count;
        public int ParticleCount=>count;
        public float ParticleRadius=>radius;
        public float RemainingAmount=>(float)Math.Max(0,remaining);
        public Vector3 GetParticlePosition(int index)=>positions[index];
        public float GetParticleAmount(int index)=>amounts[index];
        public int GetParticleRegion(int index)=>regions[index];
        public Vector3 RegionAnchor(int region)
        {for(int i=0;i<count;i++)if(regions[i]==region)return positions[i];var p=owner.Pockets[region];return new Vector3(p.center.x,p.observations[0].y,p.center.y);}
        public float MeanHeight {get {float sum=0;for(int i=0;i<count;i++)sum+=positions[i].y;return count==0?access.CavityFloor:sum/count;}}

        public CavityBloodLiquid(AbdominalAccessController geometry,CavityBloodReservoir reservoir,DclArt art,DclScenarioProfile settings=null)
        {
            access=geometry;owner=reservoir;
            initialCount=Mathf.Clamp(settings?settings.bloodParticleCount:768,384,3072)/6*6;
            radius=Mathf.Clamp(settings?settings.bloodParticleRadius:0.003f,0.002f,0.005f);
            smoothing=radius*3;unitMass=6f/initialCount;
            viscosity=Mathf.Clamp(settings?settings.bloodViscosity:36,1,60);surfaceAdhesion=Mathf.Clamp01(settings?settings.bloodSurfaceAdhesion:0.85f);suctionReach=settings?settings.bloodSuctionReach:0.045f;
            visualInterval=1/Mathf.Clamp(settings?settings.bloodSurfaceUpdates:15,10,30);
            int capacity=initialCount*2;
            positions=new Vector3[capacity];previous=new Vector3[capacity];velocities=new Vector3[capacity];
            amounts=new float[capacity];regions=new int[capacity];
            anatomy=new CavityBloodAnatomy(access);
            root=new GameObject("Simulated blood particles");root.transform.SetParent(access.Frame,false);
            var source=Resources.Load<Material>("SurgeryBlood/Cavity Liquid");
            if(!source)throw new InvalidOperationException("Missing Resources/SurgeryBlood/Cavity Liquid.");
            var material=art.Own(new Material(source){name="DCL blood particle fluid"});
            surface=new CavityBloodSurface(root,art,material,radius);
            solver=new CavityBloodParticleSolver(capacity,smoothing,radius,unitMass);
            root.AddComponent<CavityBloodLifetime>().release=Dispose;
            Reset();SetVisible(false);
        }
        public void SetVisible(bool value){visible=value;root.SetActive(value&&count>0);if(!value)StopAspiration();}
        public void Reset()
        {
            count=0;remaining=6;random=18317;accumulator=visualTime=suctionLife=0;anatomy.PrepareSeeds();
            var seeds=anatomy.Seeds;
            for(int region=0;region<6;region++)
            {
                var pocket=owner.Pockets[region];var centre=new Vector3(pocket.center.x,pocket.observations[0].y,pocket.center.y);
                float best=float.PositiveInfinity;
                foreach(var candidate in seeds)
                {
                    float distance=(new Vector2(candidate.x,candidate.z)-pocket.center).sqrMagnitude;
                    if(distance<best){centre=candidate;best=distance;}
                }
                float orientation=Random01()*Mathf.PI*2,cos=Mathf.Cos(orientation),sin=Mathf.Sin(orientation);
                for(int i=0;i<initialCount/6;i++)
                {
                    float angle=Random01()*Mathf.PI*2,spread=Mathf.Sqrt(Random01());
                    int cluster=i%8<4?0:i%8<6?1:i%8==6?2:3;
                    var offset=cluster==0?Vector2.zero:cluster==1?new Vector2(0.024f,0.032f):cluster==2?new Vector2(-0.025f,-0.024f):new Vector2(0.026f,-0.041f);
                    float width=cluster==0?0.018f:cluster==1?0.011f:cluster==2?0.007f:0.005f;
                    offset+=new Vector2(Mathf.Cos(angle)*spread*width,Mathf.Sin(angle)*spread*width*1.45f);
                    var point=centre+new Vector3(offset.x*cos-offset.y*sin,0,offset.x*sin+offset.y*cos);
                    float ground=anatomy.Sample(point.x,point.z,out _);
                    if(ground<centre.y-0.035f){point.x=Mathf.Lerp(point.x,centre.x,0.85f);point.z=Mathf.Lerp(point.z,centre.z,0.85f);ground=anatomy.Sample(point.x,point.z,out _);}
                    point.y=ground+radius+(i%3)*radius*0.8f;
                    Append(point,unitMass,region);
                }
            }
            for(int i=0;i<18;i++)SimulateStep();
            Array.Clear(velocities,0,velocities.Length);dirty=true;RebuildVisual();
        }
        void Append(Vector3 point,float amount,int region)
        {positions[count]=previous[count]=point;velocities[count]=Vector3.zero;amounts[count]=amount;regions[count]=region;count++;dirty=true;}
        public float AddAt(Vector3 point,float amount,int region)
        {
            bool wasEmpty=count==0;
            float accepted=0,available=Mathf.Min(amount,Mathf.Max(0,owner.Initial-RemainingAmount));
            float ground=anatomy.Sample(point.x,point.z,out _);point.y=Mathf.Max(point.y,ground+radius);
            for(int i=count-1;i>=Mathf.Max(0,count-32)&&available>0.0000001f;i--)
            {
                if(regions[i]!=region||amounts[i]>=unitMass||(positions[i]-point).sqrMagnitude>0.0036f)continue;
                float take=Mathf.Min(unitMass-amounts[i],available);amounts[i]+=take;available-=take;accepted+=take;
            }
            while(available>0.0000001f&&count<positions.Length)
            {float take=Mathf.Min(unitMass,available);Append(point+Vector3.up*(radius*0.2f*Random01()),take,region);available-=take;accepted+=take;}
            remaining+=accepted;dirty|=accepted>0;
            if(wasEmpty&&accepted>0&&visible)RebuildVisual();
            return accepted;
        }
        public float ConsumeCapsule(Vector3 a,Vector3 b,float contactRadius,float budget,out bool nearby)
        {
            suctionA=a;suctionB=b;suctionRadius=contactRadius;suctionLife=0.12f;nearby=false;float removed=0;
            float capture=contactRadius+radius,influence=contactRadius+suctionReach;
            for(int i=count-1;i>=0;i--)
            {
                var target=ClosestOnSegment(positions[i],a,b);float distance=(positions[i]-target).sqrMagnitude;
                if(distance<influence*influence)nearby=true;
                if(distance>capture*capture||budget<=0)continue;
                float take=Mathf.Min(amounts[i],budget);amounts[i]-=take;budget-=take;removed+=take;remaining-=take;owner.RecordRemoval(regions[i],take);dirty=true;
                if(amounts[i]>0.0000001f)continue;
                count--;positions[i]=positions[count];previous[i]=previous[count];velocities[i]=velocities[count];amounts[i]=amounts[count];regions[i]=regions[count];
            }
            if(!nearby)StopAspiration();return removed;
        }
        public void StopAspiration(){suctionLife=0;}
        public float ClearRemaining()
        {
            float cleared=RemainingAmount;
            for(int i=0;i<count;i++)owner.RecordRemoval(regions[i],amounts[i]);
            count=0;remaining=0;accumulator=visualTime=0;StopAspiration();
            RebuildVisual();root.SetActive(false);
            return cleared;
        }
        public void Disturb(Vector3 point,float impulse)
        {for(int i=0;i<count;i++)if((positions[i]-point).sqrMagnitude<0.001f)velocities[i]+=Vector3.up*impulse;}
        public bool TrySampleSurface(float x,float z,out float level)
        {
            level=float.NegativeInfinity;float reach=radius*1.8f;
            for(int i=0;i<count;i++)
            {
                float dx=x-positions[i].x,dz=z-positions[i].z,d=dx*dx+dz*dz;
                if(d<reach*reach)level=Mathf.Max(level,positions[i].y+Mathf.Sqrt(reach*reach-d)*0.7f);
            }
            return !float.IsNegativeInfinity(level);
        }
        public float SampleLevel(float x,float z)=>TrySampleSurface(x,z,out float level)?level:anatomy.Sample(x,z,out _);
        public float RegionLevel(int region)
        {float level=float.NegativeInfinity;for(int i=0;i<count;i++)if(regions[i]==region)level=Mathf.Max(level,positions[i].y+radius);return float.IsNegativeInfinity(level)?owner.Pockets[region].observations[0].y:level;}
        public void Tick(float dt)
        {
            root.SetActive(visible&&count>0);if(!visible)return;
            surface.Poll();
            dt=Mathf.Clamp(dt,0,0.1f);
            if(dt>0)
            {
                anatomy.RefreshMovingAnatomy();accumulator+=dt;
                while(accumulator>=Step){SimulateStep();accumulator-=Step;}
                visualTime+=dt;dirty=true;
            }
            if(dt==0&&(dirty||surface.HasPending)){RebuildVisual();visualTime=0;}
            else if(dirty&&visualTime>=visualInterval&&surface.Request(positions,amounts,count,unitMass)){dirty=false;visualTime=0;}
        }
        void RebuildVisual(){surface.Rebuild(positions,amounts,count,unitMass);dirty=false;}
        public void Dispose(){solver.Dispose();surface.Dispose();}
        void SimulateStep()
        {
            if(count==0)return;
            var gravity=access.Frame.InverseTransformDirection(Vector3.down)*9.81f;
            for(int i=0;i<count;i++)previous[i]=positions[i];
            solver.Begin(positions,velocities,amounts,count,gravity,Step,suctionA,suctionB,suctionRadius+suctionReach,suctionLife>0);
            for(int iteration=0;iteration<2;iteration++)
            {
                solver.Relax(Step);solver.ReadPositions(positions);
                for(int i=0;i<count;i++)Constrain(i);
                solver.WritePositions(positions);
            }
            solver.Finish(velocities,Step,viscosity);
            for(int i=0;i<count;i++)
            {
                var v=velocities[i];float ground=anatomy.Sample(positions[i].x,positions[i].z,out var normal);
                if(positions[i].y<ground+radius*2.5f&&!UnderSuction(positions[i]))
                {float into=Vector3.Dot(v,normal);if(into<0)v-=normal*into;v*=Mathf.Exp(-Step*viscosity*(2+surfaceAdhesion));}
                velocities[i]=Vector3.ClampMagnitude(v,0.6f);
            }
            suctionLife=Mathf.Max(0,suctionLife-Step);
        }
        void Constrain(int index)
        {
            var p=positions[index];float ellipse=Mathf.Pow((p.x-access.GuideX(p.z))/(access.OpenHalfWidth-radius),2)+Mathf.Pow(p.z/(access.HalfLength*0.88f),2);
            if(ellipse>1){float scale=1/Mathf.Sqrt(ellipse);p.x=access.GuideX(p.z)+(p.x-access.GuideX(p.z))*scale;p.z*=scale;}
            float ground=anatomy.Sample(p.x,p.z,out _);
            var old=previous[index];float oldGround=anatomy.Sample(old.x,old.z,out _);
            // Surface tension retains a wet film at sharp anatomical edges instead of letting
            // the height cache turn an adjacent empty column into a drain through the organ.
            bool suction=UnderSuction(p);
            float edgeDrop=Mathf.Lerp(0.015f,0.003f,surfaceAdhesion);
            if(ground<oldGround-edgeDrop&&old.y<=oldGround+radius*2.5f&&!suction)
            {p.x=old.x;p.z=old.z;ground=oldGround;}
            if(!suction&&old.y<=oldGround+radius*2.5f&&p.y<=ground+radius*3)
                p.y=Mathf.Lerp(p.y,ground+radius*1.2f,surfaceAdhesion*0.75f);
            p.y=Mathf.Max(p.y,ground+radius*1.2f);positions[index]=p;
        }
        bool UnderSuction(Vector3 point)
        {float reach=suctionRadius+suctionReach;return suctionLife>0&&(ClosestOnSegment(point,suctionA,suctionB)-point).sqrMagnitude<reach*reach;}
        static Vector3 ClosestOnSegment(Vector3 point,Vector3 a,Vector3 b)
        {var edge=b-a;return a+edge*Mathf.Clamp01(Vector3.Dot(point-a,edge)/Mathf.Max(1e-12f,edge.sqrMagnitude));}
        float Random01(){random^=random<<13;random^=random>>17;random^=random<<5;return (random&0x00ffffff)/16777216f;}
    }
}
