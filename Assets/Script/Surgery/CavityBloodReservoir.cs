using UnityEngine;

namespace Surgery
{
    public enum SuctionState { Idle, Air, Fluid, Obstructed }
    /// <summary>Conserved particle blood. Quantities and aspiration come from individual local particles.</summary>
    public sealed class CavityBloodReservoir
    {
        public sealed class Pocket
        {
            public Vector2 center,radius;
            public float initial=1,remaining=1,top,bottom;
            public readonly Vector3[] observations=new Vector3[5];
            internal CavityBloodReservoir owner;
            internal int index;
            public float Level=>owner.liquid!=null?owner.liquid.RegionLevel(index):top;
        }
        public Pocket[] Pockets {get;private set;}
        public float Removed {get;private set;}
        public float Added {get;private set;}
        public float Spilled {get;private set;}
        public float Remaining=>liquid!=null?liquid.RemainingAmount:Initial;
        public float Initial=>Pockets.Length;
        public float Floor=>access.CavityFloor;
        public float SurfaceTop=>access.Height(access.GuideX(0),0)-0.016f;
        public float Level=>liquid!=null?liquid.MeanHeight:SurfaceTop;
        public float RemainingFraction=>Remaining/Initial;
        readonly AbdominalAccessController access;
        readonly CavityBloodLiquid liquid;
        readonly CavityBloodDecals decals;
        readonly CavityBloodStaining staining;
        public CavityBloodLiquid Liquid=>liquid;
        public CavityBloodDecals Decals=>decals;
        public CavityBloodStaining Staining=>staining;
        bool visible;
        public CavityBloodReservoir(AbdominalAccessController geometry,DclArt assets,DclScenarioProfile settings=null)
        {
            access=geometry;Pockets=new Pocket[6];
            for(int i=0;i<6;i++)
            {
                int row=i/2;float z=(row-1)*access.HalfLength*0.63f;
                float width=Mathf.Sqrt(1-Mathf.Pow(z/access.HalfLength,2))*0.9f;
                float x=(i%2==0?-1:1)*width*access.OpenHalfWidth*0.43f+access.GuideX(z);
                var p=new Pocket{owner=this,index=i,center=new Vector2(x,z),radius=new Vector2(width*access.OpenHalfWidth*0.65f,access.HalfLength*0.45f),top=SurfaceTop,bottom=Floor};
                for(int sample=0;sample<5;sample++)
                {
                    float angle=(sample-1)*Mathf.PI*0.5f;
                    var point=new Vector3(x+(sample==0?0:Mathf.Cos(angle)*p.radius.x*0.45f),Floor,z+(sample==0?0:Mathf.Sin(angle)*p.radius.y*0.45f));
                    var ray=new Ray(access.Frame.TransformPoint(new Vector3(point.x,access.Height(point.x,point.z)+0.04f,point.z)),-access.Frame.up);float best=float.PositiveInfinity;
                    var surfaces=access.BloodSurfaces.Count>0?access.BloodSurfaces:access.ProtectedOrgans;
                    foreach(var c in surfaces)if(c&&c.enabled&&c.Raycast(ray,out var hit,0.8f)&&hit.distance<best){point.y=access.Frame.InverseTransformPoint(hit.point).y+0.002f;best=hit.distance;}
                    p.observations[sample]=point;
                }
                Pockets[i]=p;
            }
            liquid=new CavityBloodLiquid(access,this,assets,settings);decals=new CavityBloodDecals(access,liquid,assets,settings);
            var stainRoot=new GameObject("Organ blood staining");stainRoot.transform.SetParent(access.Frame,false);
            staining=stainRoot.AddComponent<CavityBloodStaining>();staining.Configure(access,settings);SetVisible(false);
        }
        public void SetVisible(bool value){visible=value;liquid.SetVisible(value);staining.SetVisible(value);staining.Tick(RemainingFraction);decals.SetStainOpacity(staining.DecalOpacity);decals.SetVisible(value);}
        public void Reset(){Removed=Added=Spilled=0;foreach(var p in Pockets)p.remaining=p.initial;liquid.Reset();decals.Reset();SetVisible(false);}
        public void AddBlood(Vector3 localPoint,float amount)
        {
            if(amount<=0||float.IsNaN(amount)||float.IsInfinity(amount))return;
            int nearest=0;float distance=float.PositiveInfinity;
            for(int i=0;i<Pockets.Length;i++){float d=(Pockets[i].center-new Vector2(localPoint.x,localPoint.z)).sqrMagnitude;if(d<distance){nearest=i;distance=d;}}
            Added+=amount;float accepted=liquid.AddAt(localPoint,amount,nearest);Pockets[nearest].remaining+=accepted;Spilled+=amount-accepted;
        }
        internal void RecordRemoval(int region,float amount){Removed+=amount;Pockets[region].remaining=Mathf.Max(0,Pockets[region].remaining-amount);}
        public float ClearRemaining(){float cleared=liquid.ClearRemaining();Tick(0);return cleared;}
        public float ClearFraction(int index)
        {
            int clear=0;foreach(var point in Pockets[index].observations)if(!liquid.TrySampleSurface(point.x,point.z,out float level)||level<=point.y)clear++;
            return clear/5f;
        }
        public float MinimumVisibility {get {float result=1;for(int i=0;i<Pockets.Length;i++)result=Mathf.Min(result,ClearFraction(i));return result;}}
        public float RemoveAt(Vector3 tipWorld,float radius,float amount,out SuctionState state)=>RemoveAlongPorts(tipWorld,access.Frame.forward,0,radius,amount,out state);
        public float RemoveAlongPorts(Vector3 centre,Vector3 axis,float halfLength,float radius,float amount,out SuctionState state)
        {
            state=SuctionState.Air;
            if(!visible||access.Opening<0.999f||amount<=0||Remaining<=0.0000001f)return 0;
            axis=axis.normalized;var a=centre-axis*halfLength;var b=centre+axis*halfLength;
            if(PortBlocked(centre,radius)&&PortBlocked(a,radius)&&PortBlocked(b,radius)){state=SuctionState.Obstructed;return 0;}
            float removed=liquid.ConsumeCapsule(access.Frame.InverseTransformPoint(a),access.Frame.InverseTransformPoint(b),radius,amount,out bool nearby);
            if(removed>0||nearby)state=SuctionState.Fluid;
            return removed;
        }
        bool PortBlocked(Vector3 point,float radius)
        {
            if(!InsideOrgan(point))return false;
            // Fenestrations on a guard that touches tissue can still be exposed to surface blood.
            if(!InsideOrgan(point+access.Frame.up*radius)||!InsideOrgan(point-access.Frame.up*radius))return false;
            if(!InsideOrgan(point+access.Frame.right*radius)||!InsideOrgan(point-access.Frame.right*radius))return false;
            return InsideOrgan(point+access.Frame.forward*radius)&&InsideOrgan(point-access.Frame.forward*radius);
        }
        bool InsideOrgan(Vector3 point)
        {
            bool backfaces=Physics.queriesHitBackfaces;
            try
            {
                Physics.queriesHitBackfaces=true;
                // Query from the same anterior direction as the anatomical collision cache.
                // Sideways parity rays misclassify the open/multi-shell bowel meshes in this model.
                var direction=-access.Frame.up;
                foreach(var organ in access.ProtectedOrgans)
                {
                    if(!organ||!organ.enabled||!organ.gameObject.activeInHierarchy||!organ.bounds.Contains(point))continue;
                    float remaining=organ.bounds.size.magnitude+0.01f;var origin=point-direction*remaining;int crossings=0;
                    // Scaled mesh colliders can report a triangle beyond the requested endpoint.
                    // Count only crossings before the port, never tissue lying underneath it.
                    while(remaining>0.0001f&&crossings<64&&organ.Raycast(new Ray(origin,direction),out var hit,remaining-0.0001f)&&hit.distance<remaining-0.0001f)
                    {float advance=hit.distance+0.00002f;origin+=direction*advance;remaining-=advance;crossings++;}
                    if((crossings&1)!=0)return true;
                }
                return false;
            }
            finally{Physics.queriesHitBackfaces=backfaces;}
        }
        /// <param name="dt">Active procedure time. Zero freezes the particles.</param>
        public void Tick(float dt){liquid.Tick(dt);staining.Tick(RemainingFraction);decals.SetStainOpacity(staining.DecalOpacity);decals.Tick();}
        public void Dispose(){liquid.Dispose();decals.Dispose();if(staining)staining.Dispose();}
    }
}
