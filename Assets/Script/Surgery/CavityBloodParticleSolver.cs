using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Surgery
{
    /// <summary>Persistent Burst jobs for fluid neighbour pressure and viscosity. No per-step allocations.</summary>
    internal sealed class CavityBloodParticleSolver : IDisposable
    {
        NativeArray<float3> positions,previous,velocities,delta;
        NativeArray<float> pressure,nearPressure,masses;
        NativeParallelMultiHashMap<int3,int> grid;
        int count;
        readonly float range,radius,unitMass;
        bool disposed;
        public CavityBloodParticleSolver(int capacity,float supportRadius,float particleRadius,float particleMass)
        {
            range=supportRadius;radius=particleRadius;unitMass=particleMass;
            positions=new NativeArray<float3>(capacity,Allocator.Persistent);previous=new NativeArray<float3>(capacity,Allocator.Persistent);
            velocities=new NativeArray<float3>(capacity,Allocator.Persistent);delta=new NativeArray<float3>(capacity,Allocator.Persistent);
            pressure=new NativeArray<float>(capacity,Allocator.Persistent);nearPressure=new NativeArray<float>(capacity,Allocator.Persistent);masses=new NativeArray<float>(capacity,Allocator.Persistent);
            grid=new NativeParallelMultiHashMap<int3,int>(capacity,Allocator.Persistent);
        }
        public void Begin(Vector3[] points,Vector3[] motion,float[] amounts,int length,Vector3 gravity,float dt,Vector3 a,Vector3 b,float influence,bool suction)
        {
            count=length;
            for(int i=0;i<count;i++){positions[i]=points[i];velocities[i]=motion[i];masses[i]=amounts[i]/unitMass;}
            new Predict{positions=positions,previous=previous,velocities=velocities,gravity=gravity,dt=dt,a=a,b=b,influence=influence,suction=suction}.Schedule(count,64).Complete();
        }
        JobHandle BuildGrid()
        {grid.Clear();return new Hash{positions=positions,grid=grid.AsParallelWriter(),range=range}.Schedule(count,64);}
        public void Relax(float dt)
        {
            var hash=BuildGrid();
            var density=new Density{positions=positions,masses=masses,grid=grid,pressure=pressure,nearPressure=nearPressure,range=range}.Schedule(count,64,hash);
            var correction=new Relaxation{positions=positions,grid=grid,pressure=pressure,nearPressure=nearPressure,delta=delta,range=range,radius=radius,dt=dt}.Schedule(count,64,density);
            new Apply{positions=positions,delta=delta,radius=radius}.Schedule(count,64,correction).Complete();
        }
        public void ReadPositions(Vector3[] points){for(int i=0;i<count;i++)points[i]=positions[i];}
        public void WritePositions(Vector3[] points){for(int i=0;i<count;i++)positions[i]=points[i];}
        public void Finish(Vector3[] motion,float dt,float viscosity)
        {
            new Velocity{positions=positions,previous=previous,velocities=velocities,dt=dt}.Schedule(count,64).Complete();
            var hash=BuildGrid();
            new Viscosity{positions=positions,velocities=velocities,grid=grid,output=delta,range=range,blend=(1-math.exp(-viscosity*dt))*0.85f,drag=math.exp(-dt*math.max(1.2f,viscosity*0.16f))}.Schedule(count,64,hash).Complete();
            for(int i=0;i<count;i++)motion[i]=delta[i];
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            if(positions.IsCreated)positions.Dispose();if(previous.IsCreated)previous.Dispose();if(velocities.IsCreated)velocities.Dispose();if(delta.IsCreated)delta.Dispose();
            if(pressure.IsCreated)pressure.Dispose();if(nearPressure.IsCreated)nearPressure.Dispose();if(masses.IsCreated)masses.Dispose();if(grid.IsCreated)grid.Dispose();
        }
        static int3 Cell(float3 p,float h)=>(int3)math.floor(p/h);
        [BurstCompile(CompileSynchronously=true)]
        struct Predict : IJobParallelFor
        {
            public NativeArray<float3> positions,previous,velocities;
            public float3 gravity,a,b;public float dt,influence;public bool suction;
            public void Execute(int i)
            {
                var p=positions[i];previous[i]=p;var v=velocities[i]+gravity*dt;
                if(suction)
                {
                    var edge=b-a;var target=a+edge*math.saturate(math.dot(p-a,edge)/math.max(1e-12f,math.lengthsq(edge)));var d=target-p;float length=math.length(d);
                    if(length<influence)v=math.lerp(v,d/math.max(length,0.001f)*0.65f,1-math.exp(-dt*80*(1-length/influence)));
                }
                positions[i]=p+v*math.min(1,0.6f/math.max(0.00001f,math.length(v)))*dt;velocities[i]=v;
            }
        }
        [BurstCompile(CompileSynchronously=true)]
        struct Hash : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> positions;
            public NativeParallelMultiHashMap<int3,int>.ParallelWriter grid;
            public float range;
            public void Execute(int i){grid.Add(Cell(positions[i],range),i);}
        }
        [BurstCompile(CompileSynchronously=true)]
        struct Density : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> positions;
            [ReadOnly] public NativeArray<float> masses;
            [ReadOnly] public NativeParallelMultiHashMap<int3,int> grid;
            public NativeArray<float> pressure,nearPressure;public float range;
            public void Execute(int i)
            {
                var p=positions[i];var cell=Cell(p,range);float density=0,near=0,squared=range*range;
                for(int z=-1;z<=1;z++)for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                {
                    if(!grid.TryGetFirstValue(cell+new int3(x,y,z),out int j,out var iterator))continue;
                    do{if(j==i)continue;float d=math.lengthsq(positions[j]-p);if(d>=squared)continue;float q=1-math.sqrt(d)/range;density+=q*q*masses[j];near+=q*q*q*masses[j];}while(grid.TryGetNextValue(out j,ref iterator));
                }
                pressure[i]=math.max(-0.6f,2.5f*(density-3.5f));nearPressure[i]=3*near;
            }
        }
        [BurstCompile(CompileSynchronously=true)]
        struct Relaxation : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> positions;
            [ReadOnly] public NativeArray<float> pressure,nearPressure;
            [ReadOnly] public NativeParallelMultiHashMap<int3,int> grid;
            public NativeArray<float3> delta;public float range,radius,dt;
            public void Execute(int i)
            {
                var p=positions[i];var cell=Cell(p,range);var correction=float3.zero;float squared=range*range;
                for(int z=-1;z<=1;z++)for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                {
                    if(!grid.TryGetFirstValue(cell+new int3(x,y,z),out int j,out var iterator))continue;
                    do
                    {
                        if(j==i)continue;var edge=positions[j]-p;float d=math.lengthsq(edge);if(d>=squared)continue;
                        float length=math.sqrt(d),q=1-length/range;
                        float displacement=dt*dt*((pressure[i]+pressure[j])*q+(nearPressure[i]+nearPressure[j])*q*q)*0.25f;
                        var direction=length>0.000001f?edge/length:new float3(i<j?1:-1,0,0);
                        correction-=direction*math.clamp(displacement,-radius*0.08f,radius*0.2f);
                    }while(grid.TryGetNextValue(out j,ref iterator));
                }
                delta[i]=correction;
            }
        }
        [BurstCompile(CompileSynchronously=true)]
        struct Apply : IJobParallelFor
        {
            public NativeArray<float3> positions;[ReadOnly] public NativeArray<float3> delta;public float radius;
            public void Execute(int i){var d=delta[i];positions[i]+=d*math.min(1,radius*0.45f/math.max(0.000001f,math.length(d)));}
        }
        [BurstCompile(CompileSynchronously=true)]
        struct Velocity : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> positions,previous;public NativeArray<float3> velocities;public float dt;
            public void Execute(int i){velocities[i]=(positions[i]-previous[i])/dt;}
        }
        [BurstCompile(CompileSynchronously=true)]
        struct Viscosity : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> positions,velocities;
            [ReadOnly] public NativeParallelMultiHashMap<int3,int> grid;
            public NativeArray<float3> output;public float range,blend,drag;
            public void Execute(int i)
            {
                var p=positions[i];var cell=Cell(p,range);var average=velocities[i];float weight=1,squared=range*range;
                for(int z=-1;z<=1;z++)for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
                {
                    if(!grid.TryGetFirstValue(cell+new int3(x,y,z),out int j,out var iterator))continue;
                    do{if(j==i)continue;float d=math.lengthsq(positions[j]-p);if(d>=squared)continue;float q=1-math.sqrt(d)/range;average+=velocities[j]*q;weight+=q;}while(grid.TryGetNextValue(out j,ref iterator));
                }
                output[i]=math.lerp(velocities[i],average/weight,blend)*drag;
            }
        }
    }
}
