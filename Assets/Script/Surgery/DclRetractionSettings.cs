using System;
using UnityEngine;

namespace Surgery
{
    [Serializable]
    public sealed class DclRetractionSettings
    {
        public bool enabled = true;
        [Tooltip("Contact radii in metres. No pinch or controller button is required.")]
        [Range(.003f, .012f)] public float fingerRadius = .0065f;
        [Range(.008f, .03f)] public float palmRadius = .018f;
        [Range(.02f, .1f)] public float influenceRadius = .055f;
        [Tooltip("Also capped to 55% of the influence radius to limit sharp local folds.")]
        [Range(.01f, .09f)] public float skinPullLimit = .03f;
        [Range(.005f, .06f)] public float organPullLimit = .03f;
        [Range(.002f, .025f)] public float pushLimit = .012f;
        [Range(.003f, .03f)] public float releaseGap = .014f;
        [Range(.005f, .05f)] public float fingerSlip = .025f;
        [Tooltip("Contact surfaces with normals closer to horizontal can be hooked. Top touches only push.")]
        [Range(.1f, .9f)] public float hookNormalUpLimit = .65f;
        [Min(.02f)] public float trackingJumpLimit = .12f;
        [Min(10)] public float stiffness = 180;
        [Min(1)] public float damping = 28;
    }
}
