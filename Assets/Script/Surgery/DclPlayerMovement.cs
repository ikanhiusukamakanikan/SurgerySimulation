using System.Collections;
using Oculus.Interaction;
using Oculus.Interaction.Locomotion;
using UnityEngine;

namespace Surgery
{
    /// <summary>Use the rig's native controller movement, jumping and collision handling.</summary>
    [DefaultExecutionOrder(-100),DisallowMultipleComponent]
    public sealed class DclPlayerMovement : MonoBehaviour
    {
        [Tooltip("Extra player height in metres, applied to the tracked camera and hands through the locomotor.")]
        [Min(0f)] public float heightOffset=1f;
        [Header("Session locations")]
        [Tooltip("Main-menu destination, authored at the Camera Rig origin height.")]
        public Transform spawnPoint;
        [Tooltip("Practice/Assessment destination, authored at the Camera Rig origin height.")]
        public Transform simulationStartPoint;
        FirstPersonLocomotor[] locomotors;
        LocomotionEventsConnection[] connections;
        bool[] connectionEnabled;
        DclProcedureUi ui;
        bool movementAllowed;
        UniqueIdentifier teleportIdentifier;

        void Awake()
        {
            teleportIdentifier=UniqueIdentifier.Generate(Context.Global.GetInstance(),this);
            locomotors=GetComponentsInChildren<FirstPersonLocomotor>(true);
            connections=GetComponentsInChildren<LocomotionEventsConnection>(true);
            connectionEnabled=new bool[connections.Length];
            for(int i=0;i<connections.Length;i++){connectionEnabled[i]=connections[i].enabled;connections[i].enabled=false;}
            ui=FindAnyObjectByType<DclProcedureUi>(FindObjectsInactive.Include);
            // Configure before the settings subscribe in Start. Their subscriptions
            // apply the current value and enable both slide movement and jump actions.
            foreach(var setting in GetComponentsInChildren<MovingSetting>(true))
                setting.ControllerMovement.Value=MovingSetting.MovementStyle.Slide;
            foreach(var setting in GetComponentsInChildren<MovementAimingSetting>(true))
                setting.Aiming.Value=MovementAimingSetting.AimingStyle.Facing;
        }

        IEnumerator Start()
        {
            // Let the native locomotor and standing settings finish Start first.
            yield return null;
            TeleportTo(spawnPoint, orientToDestination: true);
        }

        public void TeleportToSpawn()=>TeleportTo(spawnPoint);
        public void TeleportToSimulation()=>TeleportTo(simulationStartPoint);

        void TeleportTo(Transform destination, bool orientToDestination = false)
        {
            if(!destination||!isActiveAndEnabled)return;
            var rotation=orientToDestination?Quaternion.Euler(0,destination.eulerAngles.y,0):Quaternion.identity;
            var rotationType=orientToDestination?LocomotionEvent.RotationType.Absolute:LocomotionEvent.RotationType.None;
            foreach(var locomotor in locomotors)
            {
                if(!locomotor||!locomotor.isActiveAndEnabled)continue;
                locomotor.HeightOffset=heightOffset;
                locomotor.Velocity=Vector3.zero;
                // Meta teleports the feet, while these scene markers describe the rig
                // origin. Retain the existing standing/seated and tracked-head offsets.
                float originOffset=heightOffset+(locomotor.IsCrouching?locomotor.CrouchHeightOffset:0);
                var pose=new Pose(destination.position-Vector3.up*originOffset,rotation);
                locomotor.HandleLocomotionEvent(new LocomotionEvent(teleportIdentifier.ID,pose,
                    LocomotionEvent.TranslationType.Absolute,rotationType));
                return;
            }
            if(locomotors.Length==0)
            {
                if(orientToDestination)transform.SetPositionAndRotation(destination.position,rotation);
                else transform.position=destination.position;
            }
        }

        void OnDestroy()
        {
            if(teleportIdentifier!=null)UniqueIdentifier.Release(teleportIdentifier);
        }

        void Update()
        {
            // StandingSetting subscribes during Start and resets HeightOffset to zero.
            // Own this setting before the native locomotor's Update (execution order 0),
            // including after standing/seated changes and rig reactivation. Assign an
            // absolute offset so repeated frames never accumulate extra height.
            foreach(var locomotor in locomotors)
                if(locomotor&&locomotor.HeightOffset!=heightOffset)
                    locomotor.HeightOffset=heightOffset;
            bool allowed=ui&&ui.AllowsPlayerMovement;
            for(int i=0;i<connections.Length;i++)
                if(connections[i])connections[i].enabled=allowed&&connectionEnabled[i];
            foreach(var locomotor in locomotors)
            {
                if(!locomotor||!locomotor.isActiveAndEnabled)continue;
                if(!allowed){locomotor.DisableMovement();locomotor.Velocity=Vector3.zero;}
                else if(!movementAllowed)locomotor.EnableMovement();
            }
            movementAllowed=allowed;
        }
    }
}
