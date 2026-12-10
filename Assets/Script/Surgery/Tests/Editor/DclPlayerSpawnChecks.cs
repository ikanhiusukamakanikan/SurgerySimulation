using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Oculus.Interaction.Locomotion;
using UnityEditor;
using UnityEngine;
using NativeCharacter = Oculus.Interaction.Locomotion.CharacterController;

namespace Surgery.Editor
{
    public static class DclPlayerSpawnChecks
    {
        static int checks;
        static void Check(bool value,string message)
        {checks++;if(!value)throw new Exception("Player spawn check failed: "+message);}
        static void Call(object owner,string method)
        {owner.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(owner,null);}
        static void Set(object owner,string property,object value)
        {owner.GetType().GetProperty(property).SetValue(owner,value);}

        [MenuItem("Tools/Surgery/Run Player Spawn Checks")]
        public static void Run()
        {
            checks=0;
            var fixture=new GameObject("Player spawn checks");
            try
            {
                var rig=new GameObject("Rig").transform;rig.SetParent(fixture.transform);
                rig.position=new Vector3(2,2.68f,3);
                var eye=new GameObject("Tracked head").transform;eye.SetParent(rig,false);
                eye.localPosition=new Vector3(.35f,1.6f,-.25f);eye.localRotation=Quaternion.Euler(20,35,0);
                var body=new GameObject("Character");body.transform.SetParent(rig,false);
                var capsule=body.AddComponent<CapsuleCollider>();capsule.height=2;capsule.radius=.2f;
                var character=body.AddComponent<NativeCharacter>();character.InjectCapsule(capsule);character.LayerMask=0;
                var locomotor=body.AddComponent<FirstPersonLocomotor>();locomotor.InjectAllFirstPersonLocomotor(character,eye,rig);
                locomotor.DisableMovement();
                var movement=rig.gameObject.AddComponent<DclPlayerMovement>();Call(movement,"Awake");
                var spawn=new GameObject("Spawn").transform;spawn.SetParent(fixture.transform);spawn.position=new Vector3(-2.509f,2.68f,.002f);spawn.rotation=Quaternion.Euler(0,80,0);
                var simulation=new GameObject("Simulation").transform;simulation.SetParent(fixture.transform);simulation.position=new Vector3(-.664f,2.68f,-.5343f);simulation.rotation=Quaternion.Euler(0,170,0);
                movement.spawnPoint=spawn;movement.simulationStartPoint=simulation;
                void Flush(bool preserveView=true)
                {
                    var viewRotation=eye.rotation;
                    Call(locomotor,"LateUpdate");Call(locomotor,"LastUpdate");
                    if(preserveView)Check(Quaternion.Angle(eye.rotation,viewRotation)<.1f,"session teleport preserves tracked head rotation");
                }
                void At(Transform target,string context)
                {
                    var feet=character.Pose.position-Vector3.up*(character.Height*.5f+character.SkinWidth);
                    Check(Vector2.Distance(new Vector2(feet.x,feet.z),new Vector2(target.position.x,target.position.z))<.001f,context+" destination XZ");
                    Check(Mathf.Abs(rig.position.y-target.position.y)<.001f,context+" rig height preserves offset");
                    Check(locomotor.Velocity==Vector3.zero,context+" clears previous velocity");
                    Check(Mathf.Abs(locomotor.HeightOffset-movement.heightOffset)<.0001f,context+" retains configured height offset");
                }
                // Match a normal native frame before issuing the first deferred teleport.
                Call(locomotor,"CatchUpCharacterToPlayer");Call(locomotor,"LastUpdate");
                var start=(IEnumerator)typeof(DclPlayerMovement).GetMethod("Start",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(movement,null);
                Check(start.MoveNext(),"initial spawn waits for native Start");
                Check(!start.MoveNext(),"initial spawn is requested after native Start");Flush(preserveView: false);At(spawn,"initial main menu");
                Check(Vector3.Angle(Vector3.ProjectOnPlane(eye.forward,Vector3.up),spawn.forward)<.1f,"initial spawn aligns to the menu");

                var owner=fixture.AddComponent<DclScenarioController>();owner.playerMovement=movement;
                Set(owner,"Recorder",new DclSessionRecorder());
                var uiObject=new GameObject("Menu");uiObject.transform.SetParent(fixture.transform);
                var ui=uiObject.AddComponent<DclProcedureUi>();ui.screens=Array.Empty<GameObject>();Set(ui,"Scenario",owner);
                foreach(var mode in new[]{DclMode.Training,DclMode.Assessment})
                {
                    eye.localRotation=Quaternion.Euler(-22,mode==DclMode.Training?42:-30,13);
                    owner.mode=mode;Set(owner,"Ready",true);Set(owner,"Phase",DclPhase.Incision);
                    typeof(DclScenarioController).GetField("interfaceLocked",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(owner,false);
                    // Arrival uses the same native API as StartProcedure; this fixture
                    // isolates locomotion from the blood/anatomy initialization.
                    locomotor.Velocity=new Vector3(1,2,3);movement.TeleportToSimulation();Flush();
                    At(simulation,mode+" arrives at simulation point");
                    Call(owner,"FinishProcedure");Flush();
                    Check(owner.Phase==DclPhase.Debrief,mode+" completes");At(simulation,mode+" completion keeps player at the operation");
                    Set(owner,"Ready",false);ui.Show(DclUiScreen.Results);Flush();At(simulation,mode+" result screen does not teleport");
                    ui.Act(DclUiCommand.MainMenu);Flush();Check(ui.Screen==DclUiScreen.MainMenu,mode+" result action opens Main Menu");At(spawn,mode+" result Main Menu action returns home");
                }

                Set(owner,"Ready",false);
                movement.TeleportToSimulation();Flush();ui.Show(DclUiScreen.MainMenu);Flush();At(simulation,"screen refresh alone does not teleport");
                ui.ResetReview();Flush();At(simulation,"retry/reset UI preparation does not teleport");
                ui.Act(DclUiCommand.MainMenu);Flush();At(spawn,"explicit main menu navigation");
                movement.TeleportToSimulation();Flush();ui.Act(DclUiCommand.Review);Flush();Check(ui.Screen==DclUiScreen.MainMenu,"legacy result command opens Main Menu");At(spawn,"legacy result command returns home");
                movement.TeleportToSimulation();Flush();var before=rig.position;
                ui.Show(DclUiScreen.Settings);Flush();Check(Vector3.Distance(rig.position,before)<.001f,"other screens do not teleport");
                ui.homeConfirm=new GameObject("Exit confirmation");ui.homeConfirm.transform.SetParent(fixture.transform);
                ui.Act(DclUiCommand.CancelHome);Flush();Check(Vector3.Distance(rig.position,before)<.001f,"cancelling exit does not teleport");
                ui.Act(DclUiCommand.ConfirmHome);Flush();At(spawn,"confirmed return to main menu");
                movement.TeleportToSimulation();Flush();owner.ReturnPlayerToSpawn();Flush();At(spawn,"scenario return routing");

                for(int i=0;i<3;i++){movement.TeleportToSimulation();Flush();At(simulation,"repeat simulation "+i);movement.TeleportToSpawn();Flush();At(spawn,"repeat spawn "+i);}
                locomotor.Crouch(true);movement.TeleportToSimulation();Flush();At(simulation,"synthetic crouch preserves rig height");
                movement.spawnPoint=null;before=rig.position;movement.TeleportToSpawn();Flush();Check(Vector3.Distance(rig.position,before)<.001f,"unassigned marker is safe");

                var fallback=new GameObject("Rig without locomotor").transform;fallback.SetParent(fixture.transform);
                fallback.rotation=Quaternion.Euler(12,53,-7);
                var fallbackRotation=fallback.rotation;
                var fallbackMovement=fallback.gameObject.AddComponent<DclPlayerMovement>();Call(fallbackMovement,"Awake");
                fallbackMovement.spawnPoint=spawn;fallbackMovement.simulationStartPoint=simulation;
                fallbackMovement.TeleportToSimulation();
                Check(fallback.position==simulation.position&&Quaternion.Angle(fallback.rotation,fallbackRotation)<.1f,"fallback simulation teleport only changes position");
                fallbackMovement.TeleportToSpawn();
                Check(fallback.position==spawn.position&&Quaternion.Angle(fallback.rotation,fallbackRotation)<.1f,"fallback menu teleport only changes position");

                File.WriteAllText("Library/dcl-player-spawn-checks.txt","PASS: "+checks+" checks; native deferred teleports, tracked-head rotation, height, velocity, both modes, completion, main menu, exit confirmation, repeated transitions, crouch, missing marker and transform fallback.");
                Debug.Log("DCL PLAYER SPAWN CHECKS PASSED: "+checks);
            }
            finally{UnityEngine.Object.DestroyImmediate(fixture);}
        }
    }
}
