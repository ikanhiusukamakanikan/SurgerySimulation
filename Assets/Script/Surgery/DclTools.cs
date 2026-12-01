using UnityEngine;

namespace Surgery
{
    public sealed class DclTools
    {
        public DclGrabItem Suction {get;private set;}
        public DclGrabItem[] Clots {get;private set;}
        public DclGrabItem[] Items {get;private set;}
        public DclSceneEquipment Equipment {get;}
        public int DisposedCount {get {int count=0;foreach(var c in Clots)if(c.Disposed)count++;return count;}}
        public Transform Disposal {get;private set;}
        readonly Transform frame;
        readonly AbdominalAccessController access;
        readonly CavityBloodReservoir reservoir;
        readonly DclArt art;
        readonly Transform fill;
        readonly Transform canister;
        readonly LineRenderer hose;
        int suctionHandle=SoundManager.InvalidHandle;
        SoundSO suctionSound;
        readonly float[] disposalHold=new float[4];
        readonly GameObject[] trayMarks=new GameObject[4];
        readonly bool[] heldBefore;
        readonly int[] pointerBefore;
        readonly string[] kindBefore;
        readonly float[] settling=new float[4];
        public SuctionState State {get;private set;}
        public DclTools(AbdominalAccessController geometry,CavityBloodReservoir liquid,DclArt assets,DclScenarioProfile settings,DclSceneEquipment equipment=null)
        {
            access=geometry;frame=geometry.Frame;reservoir=liquid;art=assets;Equipment=equipment;
            GameObject tool;
            if(Equipment)
            {
                Equipment.Initialize(frame,art,settings);Suction=Equipment.Suction;tool=Suction.gameObject;Disposal=Equipment.Bowl.transform;fill=Equipment.bloodFill;canister=Equipment.container;
            }
            else
            {
            var shelf=new GameObject("Instrument cradle").transform;shelf.SetParent(frame,false);shelf.localPosition=new Vector3(-0.43f,-0.04f,-access.HalfLength*0.38f);
            DclArt.Shape(shelf,"Instrument tray",PrimitiveType.Cube,Vector3.zero,new Vector3(0.22f,0.015f,0.40f),art.tray,true);
            tool=new GameObject("Temporary Poole suction");tool.SetActive(false);tool.transform.SetParent(frame,false);tool.transform.localPosition=shelf.localPosition+new Vector3(0,0.035f,-0.05f);
            DclArt.Shape(tool.transform,"Handle",PrimitiveType.Capsule,Vector3.zero,new Vector3(0.023f,0.05f,0.023f),art.metal).transform.localRotation=Quaternion.Euler(90,0,0);
            DclArt.Shape(tool.transform,"Suction shaft",PrimitiveType.Cylinder,new Vector3(0,0,0.09f),new Vector3(0.008f,0.065f,0.008f),art.metal).transform.localRotation=Quaternion.Euler(90,0,0);
            DclArt.Shape(tool.transform,"Fenestrated guard",PrimitiveType.Capsule,new Vector3(0,0,0.17f),new Vector3(0.024f,0.028f,0.024f),art.metal).transform.localRotation=Quaternion.Euler(90,0,0);
            for(int row=0;row<3;row++)for(int hole=0;hole<8;hole++)
            {float angle=hole*Mathf.PI/4;DclArt.Shape(tool.transform,"Guard port",PrimitiveType.Sphere,new Vector3(Mathf.Sin(angle)*0.012f,Mathf.Cos(angle)*0.012f,0.154f+row*0.014f),Vector3.one*0.004f,art.dark);}
            DclArt.ReplaceVisual(tool.transform,settings.suctionVisualPrefab,null,Vector3.zero,Vector3.one);
            var collider=tool.AddComponent<CapsuleCollider>();collider.direction=2;collider.center=new Vector3(0,0,0.075f);collider.height=0.23f;collider.radius=0.014f;
            Suction=tool.AddComponent<DclGrabItem>();Suction.grabbable=DclArt.MakeGrabbable(tool);
            Suction.tip=new GameObject("Suction ports").transform;Suction.tip.SetParent(tool.transform,false);Suction.tip.localPosition=settings.suctionPortsLocal;
            tool.SetActive(true);Suction.SetHome();
            Disposal=new GameObject("Clot disposal tray").transform;Disposal.SetParent(frame,false);Disposal.localPosition=new Vector3(0.43f,-0.04f,-access.HalfLength*0.38f);
            DclArt.Shape(Disposal,"Disposal base",PrimitiveType.Cube,Vector3.zero,new Vector3(0.22f,0.015f,0.34f),art.tray,true);
            for(int side=-1;side<=1;side+=2)DclArt.Shape(Disposal,"Disposal rim",PrimitiveType.Cube,new Vector3(side*0.11f,0.015f,0),new Vector3(0.008f,0.04f,0.34f),art.metal,true);
            for(int side=-1;side<=1;side+=2)DclArt.Shape(Disposal,"Disposal rim",PrimitiveType.Cube,new Vector3(0,0.015f,side*0.17f),new Vector3(0.22f,0.04f,0.008f),art.metal,true);
            }
            Clots=new DclGrabItem[4];
            for(int i=0;i<4;i++)
            {
                var p=reservoir.Pockets[i+1];var go=new GameObject("Large clot "+(i+1));go.SetActive(false);go.transform.SetParent(frame,false);
                go.transform.localPosition=reservoir.Liquid.RegionAnchor(i+1)+Vector3.up*0.009f;
                DclArt.Shape(go.transform,"Clot body",PrimitiveType.Sphere,Vector3.zero,new Vector3(0.035f,0.018f,0.027f),art.clot);
                for(int lobe=0;lobe<3;lobe++)DclArt.Shape(go.transform,"Clot lobe",PrimitiveType.Sphere,new Vector3(Mathf.Cos(lobe*2.1f)*0.013f,0,Mathf.Sin(lobe*2.1f)*0.01f),new Vector3(0.019f,0.013f,0.018f),art.clot);
                DclArt.ReplaceVisual(go.transform,settings.clotVisualPrefab,null,Vector3.zero,Vector3.one);
                var box=go.AddComponent<BoxCollider>();box.size=new Vector3(0.043f,0.023f,0.034f);
                var item=go.AddComponent<DclGrabItem>();item.grabbable=DclArt.MakeGrabbable(go,0.025f);item.isClot=true;item.clotIndex=i;item.SetHome();Clots[i]=item;
                if(!Equipment){trayMarks[i]=DclArt.Shape(Disposal,"Disposed clot "+(i+1),PrimitiveType.Sphere,new Vector3(-0.045f+(i%2)*0.09f,0.02f,-0.065f+(i/2)*0.12f),new Vector3(0.035f,0.012f,0.03f),art.clot);trayMarks[i].SetActive(false);}
            }
            if(!Equipment)
            {
            canister=new GameObject("Suction collection canister").transform;canister.SetParent(frame,false);canister.localPosition=new Vector3(-0.38f,0.015f,access.HalfLength*0.7f);
            DclArt.Shape(canister,"Canister base",PrimitiveType.Cylinder,Vector3.zero,new Vector3(0.10f,0.006f,0.10f),art.metal);
            DclArt.Shape(canister,"Canister lid",PrimitiveType.Cylinder,new Vector3(0,0.16f,0),new Vector3(0.10f,0.007f,0.10f),art.metal);
            for(int i=-1;i<=1;i+=2)DclArt.Shape(canister,"Canister support",PrimitiveType.Cube,new Vector3(i*0.048f,0.08f,0),new Vector3(0.005f,0.16f,0.005f),art.metal);
            fill=DclArt.Shape(canister,"Collected simulated blood",PrimitiveType.Cylinder,new Vector3(0,0.005f,0),new Vector3(0.088f,0.001f,0.088f),art.blood).transform;
            hose=Line(frame,"Suction hose",settings.suctionHoseMaterial?settings.suctionHoseMaterial:art.fascia,0.006f,18);
            }
            var items=new System.Collections.Generic.List<DclGrabItem>{Suction};items.AddRange(Clots);if(Equipment)items.AddRange(Equipment.Instruments);Items=items.ToArray();
            heldBefore=new bool[Items.Length];pointerBefore=new int[Items.Length];kindBefore=new string[Items.Length];
        }
        public static LineRenderer Line(Transform parent,string name,Material material,float width,int count)
        {var line=new GameObject(name).AddComponent<LineRenderer>();line.transform.SetParent(parent,false);line.useWorldSpace=false;line.positionCount=count;line.widthMultiplier=width;line.sharedMaterial=material;line.generateLightingData=true;line.numCapVertices=2;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;return line;}
        public bool AnyHeld {get {foreach(var item in Items)if(item&&item.IsHeld)return true;return false;}}
        public void ShowClots(bool show){foreach(var c in Clots)if(!c.Disposed)c.gameObject.SetActive(show);}
        public void Reset()
        {
            foreach(var item in Items)if(!item.isClot)item.Recover();
            for(int i=0;i<Clots.Length;i++){BowlCollision(Clots[i],false);Clots[i].transform.SetParent(frame,true);Clots[i].transform.localScale=Vector3.one;Clots[i].ResetItem();Clots[i].gameObject.SetActive(false);if(trayMarks[i])trayMarks[i].SetActive(false);disposalHold[i]=settling[i]=0;}
            if(Equipment){Equipment.SetFill(0);Equipment.ResetHoses();}State=SuctionState.Idle;StopSuctionAudio();ResetInteractionEdges();
        }
        public void ResetInteractionEdges(){for(int i=0;i<heldBefore.Length;i++)heldBefore[i]=Items[i].IsHeld;}
        bool InDisposal(Vector3 point)
        {if(Equipment)return Equipment.InBowl(point);var local=Disposal.InverseTransformPoint(point);return Mathf.Abs(local.x)<0.105f&&Mathf.Abs(local.z)<0.165f&&local.y>0.006f&&local.y<0.10f;}
        public void Recover(){foreach(var item in Items)item.Recover();if(Equipment)Equipment.ResetHoses();}
        public void Suspend(){StopSuctionAudio();reservoir.Liquid.StopAspiration();}
        void StopSuctionAudio(){DclAudio.Stop(suctionHandle);suctionHandle=SoundManager.InvalidHandle;suctionSound=null;}
        void UpdateSuctionAudio(bool active)
        {
            var library=DclAudio.Library;
            var desired=active&&library?(State==SuctionState.Fluid?library.suctionFluid:library.suctionAir):null;
            if(desired!=suctionSound){StopSuctionAudio();suctionSound=desired;}
            if(!desired)return;
            var manager=DclAudio.EnsureManager();
            if(manager&&!manager.IsActive(suctionHandle))suctionHandle=manager.PlayAttached(desired,Suction.transform);
        }
        public float Tick(bool active,float dt,DclScenarioProfile settings,System.Action<string,string> log)
        {
            float removed=0;State=SuctionState.Idle;
            for(int i=0;i<heldBefore.Length;i++)
            {
                var item=Items[i];bool held=item.IsHeld;string kind=held?item.InputKind:kindBefore[i];
                if(held!=heldBefore[i])log?.Invoke((held?"grab_":"release_")+kind,item.name);
                if(active&&dt>0&&item.isClot&&heldBefore[i]&&!held&&!item.Disposed&&!InDisposal(item.transform.position))log?.Invoke("clot_wrong_release",item.clotIndex.ToString());
                else if(held&&(pointerBefore[i]!=item.LastPointerId||kindBefore[i]!=kind))log?.Invoke("input_handover_"+kind,item.name);
                heldBefore[i]=held;if(held){kindBefore[i]=kind;pointerBefore[i]=item.LastPointerId;}
            }
            if(active&&Suction.IsHeld)
            {
                if(access.InstrumentAccess(Suction.transform.position,Suction.tip.position)){removed=reservoir.RemoveAlongPorts(Suction.tip.position,Suction.tip.forward,settings.suctionPortHalfLength,settings.suctionRadius+settings.suctionContactOffset,settings.suctionRate*dt,out var state);State=state;}
                else State=SuctionState.Obstructed;
            }
            if(State!=SuctionState.Fluid)reservoir.Liquid.StopAspiration();
            UpdateSuctionAudio(active&&Suction.IsHeld);
            for(int i=0;i<Clots.Length;i++)
            {
                var clot=Clots[i];if(clot.Disposed){if(Equipment&&dt>0)SettleClot(i,dt);continue;}if(!active||clot.IsHeld){disposalHold[i]=0;continue;}
                bool inside=InDisposal(clot.transform.position);
                disposalHold[i]=inside?disposalHold[i]+dt:0;
                if(disposalHold[i]>0.2f){if(Equipment)clot.DisposeIntoBowl();else{clot.DisposeIntoTray();trayMarks[i].SetActive(true);}log?.Invoke("clot_disposed",i.ToString());continue;}
                var p=frame.InverseTransformPoint(clot.transform.position);var body=clot.GetComponent<Rigidbody>();
                bool cavity=Mathf.Abs(p.x)<access.OpenHalfWidth&&Mathf.Abs(p.z)<access.HalfLength;
                if(body)body.useGravity=!cavity;
                if(cavity&&!body.isKinematic)
                {
                    p.y=Mathf.MoveTowards(p.y,reservoir.Liquid.SampleLevel(p.x,p.z)+0.012f,dt*0.1f);body.MovePosition(frame.TransformPoint(p));body.linearVelocity=Vector3.zero;
                }
                if(p.y<-1||p.sqrMagnitude>9){clot.Recover();log?.Invoke("clot_recovered",i.ToString());}
            }
            float fraction=Mathf.Clamp01(reservoir.Removed/reservoir.Initial);
            if(Equipment){Equipment.SetFill(fraction);return removed;}
            fill.localScale=new Vector3(0.088f,Mathf.Max(0.001f,0.07f*fraction),0.088f);fill.localPosition=new Vector3(0,0.008f+0.07f*fraction,0);
            var from=frame.InverseTransformPoint(Suction.transform.TransformPoint(new Vector3(0,0,-0.04f)));var to=canister.localPosition+Vector3.up*0.17f;
            for(int i=0;i<hose.positionCount;i++){float t=i/(float)(hose.positionCount-1);hose.SetPosition(i,Vector3.Lerp(from,to,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*0.08f));}
            return removed;
        }
        void BowlCollision(DclGrabItem clot,bool ignore)
        {
            if(!Equipment||!Equipment.Bowl||!ignore&&!clot.Disposed)return;var bowlBody=Equipment.Bowl.GetComponent<Rigidbody>();
            foreach(var c in clot.GetComponentsInChildren<Collider>())foreach(var wall in Equipment.Bowl.GetComponentsInChildren<Collider>())
                if(wall.attachedRigidbody==bowlBody)Physics.IgnoreCollision(c,wall,ignore);
        }
        void SettleClot(int index,float dt)
        {
            var clot=Clots[index];if(clot.transform.parent==Disposal)return;settling[index]+=dt;var body=clot.GetComponent<Rigidbody>();
            if(settling[index]<.35f||settling[index]<1&&body.linearVelocity.sqrMagnitude>.0025f)return;
            if(!InDisposal(clot.transform.position))
            {
                var bounds=Equipment.BowlBounds;int up=Equipment.BowlUpAxis,x=(up+1)%3,z=(up+2)%3;var local=bounds.center;
                local[x]+=(index%2==0?-1:1)*bounds.extents[x]*.28f;local[z]+=(index/2==0?-1:1)*bounds.extents[z]*.28f;local[up]+=Equipment.BowlUpSign*(-bounds.extents[up]+.018f);
                body.position=Disposal.TransformPoint(local);clot.transform.position=body.position;
            }
            if(!body.isKinematic){body.linearVelocity=body.angularVelocity=Vector3.zero;}body.isKinematic=true;body.useGravity=false;BowlCollision(clot,true);clot.transform.SetParent(Disposal,true);
        }
        public void Dispose(){StopSuctionAudio();if(Equipment)Equipment.Dispose();}
    }
}
