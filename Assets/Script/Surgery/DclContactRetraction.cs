using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEngine;

namespace Surgery
{
    /// <summary>Contact-only local tissue manipulation. Finger capsules are queried against patient colliders;
    /// no pinch state, button, rigid organ parenting or source asset mutation is involved.</summary>
    public sealed class DclContactRetraction : IDisposable
    {
        const float MaximumDisplacementToRadius = .55f;
        sealed class Surface
        {
            public MeshCollider collider;
            public CuttableTissue tissue;
            public bool skin, rim, ownTissue;
            public Func<Vector3, float> pin;
        }
        sealed class Contact
        {
            public Surface surface;
            public DclRetractionPatch patch;
            public int segment;
            public bool hooked;
            public float along;
            public Vector3 normal, attachment, previousCenter;
        }
        static readonly HandJointId[,] Joints =
        {
            {HandJointId.HandThumb1, HandJointId.HandThumb2, HandJointId.HandThumb3, HandJointId.HandThumbTip},
            {HandJointId.HandIndex1, HandJointId.HandIndex2, HandJointId.HandIndex3, HandJointId.HandIndexTip},
            {HandJointId.HandMiddle1, HandJointId.HandMiddle2, HandJointId.HandMiddle3, HandJointId.HandMiddleTip},
            {HandJointId.HandRing1, HandJointId.HandRing2, HandJointId.HandRing3, HandJointId.HandRingTip},
            {HandJointId.HandPinky1, HandJointId.HandPinky2, HandJointId.HandPinky3, HandJointId.HandPinkyTip}
        };
        static readonly Vector3[] ContactRays =
        {
            Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back,
            new Vector3(1,1,1).normalized,new Vector3(1,1,-1).normalized,new Vector3(1,-1,1).normalized,new Vector3(1,-1,-1).normalized,
            new Vector3(-1,1,1).normalized,new Vector3(-1,1,-1).normalized,new Vector3(-1,-1,1).normalized,new Vector3(-1,-1,-1).normalized
        };
        readonly DclScenarioController owner;
        readonly DclRetractionSettings settings;
        readonly List<Surface> surfaces = new List<Surface>();
        readonly Contact[] contacts = new Contact[12];
        readonly bool[] seen = new bool[12];
        readonly Hand[] chosen = new Hand[2];
        readonly CapsuleCollider probe;
        readonly TissueProfile elasticity;
        Hand[] hands;
        HandGrabInteractor[] grabs;
        float nextDiscovery;
        bool disposed;
        public int ActiveHooks { get; private set; }
        public int SurfaceCount => surfaces.Count;
        internal CuttableTissue ContactTissue(int id) => id >= 0 && id < contacts.Length ? contacts[id]?.surface.tissue : null;
#if UNITY_EDITOR
        internal bool ManualSamples;
        internal string Diagnostic;
#endif
        public DclContactRetraction(DclScenarioController scenario)
        {
            owner = scenario;
            settings = owner.profile.contactRetraction ?? new DclRetractionSettings();
            var go = new GameObject("DCL finger collision query"); go.transform.SetParent(owner.Access.Frame, true);
            go.layer = 2;
            probe = go.AddComponent<CapsuleCollider>();
            probe.direction = 2; probe.isTrigger = true; probe.enabled = false;
            elasticity = ScriptableObject.CreateInstance<TissueProfile>(); elasticity.name = "Contact retraction elasticity";
            Add(owner.Access.Skin.GetComponent<MeshCollider>(), owner.Access.Skin, true);
            Add(owner.Access.RetractedSkin.GetComponent<MeshCollider>(), owner.Access.RetractedSkin, true);
            Add(owner.Access.RetractionRim, owner.Access.RetractedSkin, true, true);
            var candidates = new HashSet<MeshCollider>(owner.Access.ProtectedOrgans);
            foreach (var collider in owner.Access.BloodSurfaces)
                if (collider && IsManipulable(collider.name)) candidates.Add(collider);
            foreach (var collider in candidates)
                if (collider && IsManipulable(collider.name)) Add(collider, null, false);
            DiscoverHands();
        }

        static bool IsManipulable(string name)
        {
            string n = name.ToLowerInvariant();
            return n == "liver" || n == "spleen" || n == "stomach" || n == "duodenum" || n.Contains("intestine")
                || n.Contains("colon") || n.Contains("jejunum") || n.Contains("ileum") || n.Contains("omentum")
                || n.Contains("kidney") || n == "pancreas";
        }

        void Add(MeshCollider collider, CuttableTissue tissue, bool skin, bool rim = false)
        {
            if (!collider || !collider.sharedMesh || !collider.sharedMesh.isReadable) return;
            var surface = new Surface { collider = collider, tissue = tissue, skin = skin, rim = rim };
            surface.pin = skin ? owner.Access.RetractionSkinWeight : p => OrganWeight(surface, p);
            surfaces.Add(surface);
        }

        float OrganWeight(Surface surface, Vector3 local)
        {
            if (owner.Trauma == null) return 1;
            Vector3 world = surface.collider.transform.TransformPoint(local);
            float weight = 1;
            void Pin(Transform anchor)
            {
                if (!anchor) return;
                float distance = Vector3.Distance(world, anchor.position);
                weight = Mathf.Min(weight, Mathf.SmoothStep(0, 1, distance / .025f));
            }
            // Keep authored packing, wound and pedicle targets on their actual undeformed support.
            Pin(owner.Trauma.Anatomy.Pedicle); Pin(owner.Trauma.Anatomy.LiverWound);
            foreach (var target in owner.Trauma.Anatomy.PackingTargets) Pin(target.anchor);
            return weight;
        }

        void DiscoverHands()
        {
            hands = UnityEngine.Object.FindObjectsByType<Hand>(FindObjectsInactive.Include);
            grabs = UnityEngine.Object.FindObjectsByType<HandGrabInteractor>(FindObjectsInactive.Include);
            nextDiscovery = Time.unscaledTime + 2;
        }

        bool Running => !disposed && settings.enabled && owner.Ready && !owner.Paused && !owner.Stopped
            && owner.Phase != DclPhase.Briefing && owner.Phase != DclPhase.Debrief;
        bool Available => Running && owner.Access.Opening >= .99f && (owner.Trauma == null || !owner.Trauma.Anatomy.Moving)
            && !owner.cuttingSystem.HasPendingWork;

        public void Tick(float dt)
        {
            if (disposed) return;
            if (!settings.enabled) { Reset(); return; }
            SetFrozen(!Running || dt <= 0);
            if (!Running || dt <= 0) { ReleaseAll(); return; }
            if (!Available) { ReleaseAll(); return; }
            elasticity.springStiffness = Mathf.Clamp(settings.stiffness, 10, 800);
            elasticity.damping = Mathf.Clamp(settings.damping, 1, 80);
#if UNITY_EDITOR
            if (ManualSamples) return;
#endif
            if (Time.unscaledTime >= nextDiscovery) DiscoverHands();
            Array.Clear(seen, 0, seen.Length); Array.Clear(chosen, 0, chosen.Length);
            foreach (var hand in hands)
            {
                if (!hand || !hand.isActiveAndEnabled || !hand.IsTrackedDataValid || !hand.IsHighConfidence) continue;
                int side = hand.Handedness == Handedness.Left ? 0 : 1;
                if (!chosen[side]) chosen[side] = hand;
            }
            for (int side = 0; side < 2; side++)
            {
                var hand = chosen[side]; if (!hand || HoldingInstrument(hand.Handedness)) continue;
                for (int finger = 0; finger < 5; finger++)
                {
                    int id = side * 6 + finger;
                    var contact = contacts[id];
                    // A hook keeps its original bone; it cannot hop between phalanges while pulling.
                    int begin = contact != null && contact.hooked ? contact.segment : 0;
                    int end = contact != null && contact.hooked ? begin + 1 : 3;
                    for (int segment = begin; segment < end; segment++)
                    {
                        if (!hand.GetJointPose(Joints[finger, segment], out var a) || !hand.GetJointPose(Joints[finger, segment + 1], out var b)) continue;
                        seen[id] = true;
                        float radius = settings.fingerRadius * Mathf.Clamp(hand.Scale, .7f, 1.4f);
                        if (Sample(id, segment, a.position, b.position, radius)) break;
                    }
                }
                if (hand.GetJointPose(HandJointId.HandIndex1, out var index) && hand.GetJointPose(HandJointId.HandPinky1, out var pinky)
                    && hand.GetJointPose(HandJointId.HandWristRoot, out var wrist))
                {
                    int id = side * 6 + 5; seen[id] = true;
                    Vector3 center = (index.position + pinky.position + wrist.position) / 3;
                    Sample(id, 0, center, center, settings.palmRadius, false);
                }
            }
            for (int i = 0; i < contacts.Length; i++) if (!seen[i]) contacts[i] = null;
            CountHooks();
        }

        bool HoldingInstrument(Handedness side)
        {
            foreach (var grab in grabs)
                if (grab && grab.isActiveAndEnabled && grab.Hand != null && grab.Hand.Handedness == side
                    && grab.State == InteractorState.Select) return true;
            return false;
        }

        internal bool Sample(int id, int segment, Vector3 a, Vector3 b, float radius, bool allowHook = true)
        {
#if UNITY_EDITOR
            if(ManualSamples)Diagnostic=$"available={Available} phase={owner.Phase} paused={owner.Paused} pending={owner.cuttingSystem.HasPendingWork}";
#endif
            if (!Available || id < 0 || id >= contacts.Length || !Finite(a) || !Finite(b) || radius <= 0) { if (id >= 0 && id < contacts.Length) contacts[id] = null; return false; }
            var previous = contacts[id];
            if (previous != null && previous.hooked)
            {
                if (Follow(previous, a, b, radius)) return true;
                contacts[id] = null;
                CountHooks();
                // Release requires a fresh contact on a later frame, rather than instantly reattaching.
                return false;
            }
            Surface selected = null; Vector3 point = default, normal = default; float depth = 0;
#if UNITY_EDITOR
            int queries=0,overlaps=0;
#endif
            foreach (var surface in surfaces)
            {
                var collider = surface.collider;
                var renderer = collider ? collider.GetComponent<Renderer>() : null;
                if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy || renderer && !renderer.enabled) continue;
                if (surface.skin && surface.tissue == owner.Access.Skin) continue; // Scored incision mesh is left to the scalpel.
                if (owner.Trauma != null && surface.collider.GetComponent<DclTissueFade>() is DclTissueFade fade && fade.Running) continue;
                var bounds = collider.bounds; bounds.Expand(radius * 2);
                if (!bounds.Intersects(SegmentBounds(a, b, radius))) continue;
#if UNITY_EDITOR
                queries++;
#endif
                if (!Penetration(collider, a, b, radius, out var contactPoint, out var contactNormal, out float penetration)) continue;
#if UNITY_EDITOR
                overlaps++;
#endif
                var local = owner.Access.Frame.InverseTransformPoint(contactPoint);
                if (Mathf.Abs(local.z) > owner.Access.HalfLength || Mathf.Abs(local.x) > owner.Access.HalfWidth
                    || local.y < owner.Access.CavityFloor || local.y > owner.Access.Height(local.x, local.z) + .04f) continue;
                if (penetration <= depth) continue;
                selected = surface; point = contactPoint; normal = contactNormal; depth = penetration;
            }
#if UNITY_EDITOR
            if(ManualSamples)Diagnostic+=$" queries={queries} collisions={overlaps} selected={(selected==null?"none":selected.collider.name)} probeScale={probe.transform.lossyScale}";
#endif
            if (selected == null) { contacts[id] = null; return false; }
            if (!Prepare(selected)) return false;
            var geometry = selected.tissue.ContactGeometry;
#if UNITY_EDITOR
            if(ManualSamples)Diagnostic+=$" geometry={(geometry==null?"none":geometry.vertices.Count.ToString())}";
#endif
            if (geometry == null) return false;
            // Reuse a push patch while the fingertip remains near the same point.
            DclRetractionPatch patch = previous != null && previous.surface == selected && previous.patch.geometry == geometry
                && Vector3.Distance(selected.tissue.transform.TransformPoint(previous.patch.restPoint), point) < settings.influenceRadius * .3f
                ? previous.patch : DclRetractionPatch.Create(geometry, selected.tissue.transform, point, settings.influenceRadius, selected.pin);
#if UNITY_EDITOR
            if(ManualSamples)Diagnostic+=$" patch={(patch==null?"none":patch.indices.Length.ToString())}";
#endif
            if (patch == null) return false;
            Vector3 axis = b - a;
            float along = axis.sqrMagnitude > 1e-10f ? Mathf.Clamp01(Vector3.Dot(point - a, axis) / axis.sqrMagnitude) : .5f;
            Vector3 center = Vector3.Lerp(a, b, along);
            var rotation = BoneRotation(a, b);
            bool hooked = allowHook && (selected.rim || Vector3.Dot(normal, owner.Access.Frame.up) < settings.hookNormalUpLimit);
            Vector3 anchorWorld = selected.tissue.transform.TransformPoint(geometry.vertices[patch.anchor].position);
            var contact = new Contact { surface = selected, patch = patch, segment = segment, hooked = hooked, along = along,
                normal = selected.tissue.transform.InverseTransformDirection(normal), attachment = Quaternion.Inverse(rotation) * (anchorWorld - center), previousCenter = center };
            contacts[id] = contact;
            Vector3 push = -normal * Mathf.Min(depth, settings.pushLimit);
            bool applied=selected.tissue.ApplyRetraction(patch, push, PullLimit(selected), elasticity);
            if(!applied)contacts[id]=null;
            CountHooks();
            return applied;
        }

        bool Prepare(Surface surface)
        {
            if (surface.tissue) return true;
            var receiver = surface.collider.GetComponent<DclInjuryReceiver>();
            if (receiver)
            {
                surface.tissue = owner.Injuries.PrepareReceiver(receiver);
                if (!surface.tissue) return false;
            }
            if (!surface.tissue)
            {
                surface.tissue = surface.collider.GetComponent<CuttableTissue>();
                surface.ownTissue = !surface.tissue;
                surface.tissue = owner.cuttingSystem.RegisterTissue(surface.collider.gameObject);
                if (surface.ownTissue) { surface.tissue.profileOverride = owner.cuttingSystem.defaultTissue; surface.tissue.retainComponents = true; }
            }
            surface.tissue.FreezeContactDeformation = false;
            return surface.tissue;
        }

        bool Follow(Contact contact, Vector3 a, Vector3 b, float radius)
        {
            var surface = contact.surface; var tissue = surface.tissue;
            if (!tissue || !surface.collider || !surface.collider.enabled || !surface.collider.gameObject.activeInHierarchy
                || tissue.Busy || tissue.geometry != contact.patch.geometry) return false;
            var renderer=surface.collider.GetComponent<Renderer>();
            if(renderer&&!renderer.enabled)return false;
            Vector3 center = Vector3.Lerp(a, b, contact.along);
            if (Vector3.Distance(center, contact.previousCenter) > settings.trackingJumpLimit) return false;
            contact.previousCenter = center;
            Vector3 rest = tissue.transform.TransformPoint(contact.patch.restPoint);
            Vector3 target = center + BoneRotation(a, b) * contact.attachment;
            float limit = PullLimit(surface);
            if (Vector3.Distance(target, rest) > limit + settings.releaseGap) return false;
            Vector3 actual = tissue.transform.TransformPoint(tissue.geometry.vertices[contact.patch.anchor].position);
            Vector3 normal = tissue.transform.TransformDirection(contact.normal).normalized;
            if (Vector3.Dot(center - actual, normal) > radius + settings.releaseGap) return false;
            Vector3 axis = b - a;
            float along = axis.sqrMagnitude > 1e-10f ? Vector3.Dot(actual - a, axis) / axis.sqrMagnitude : .5f;
            if (along < -settings.fingerSlip / Mathf.Max(.01f, axis.magnitude) || along > 1 + settings.fingerSlip / Mathf.Max(.01f, axis.magnitude)) return false;
            return tissue.ApplyRetraction(contact.patch, target - rest, limit, elasticity);
        }

        bool Penetration(MeshCollider surface, Vector3 a, Vector3 b, float radius, out Vector3 point, out Vector3 normal, out float depth)
        {
            Vector3 center = (a + b) * .5f; Quaternion rotation = BoneRotation(a, b);
            probe.radius = radius; probe.height = Vector3.Distance(a, b) + radius * 2;
            point = default; normal = default; depth = 0;
            if (!Physics.ComputePenetration(probe, center, rotation, surface, surface.transform.position, surface.transform.rotation, out normal, out depth))
                return SurfaceContact(surface,a,b,radius,out point,out normal,out depth);
            if (depth > radius * 2.5f) return false; // A tracking jump deep inside an organ is not a deliberate contact.
            float best = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                Vector3 sample = Vector3.Lerp(a, b, i * .5f);
                var ray = new Ray(sample + normal * (radius + depth + .002f), -normal);
                if (surface.Raycast(ray, out var hit, radius * 2 + depth + .004f) && hit.distance < best)
                { best = hit.distance; point = hit.point; }
            }
            if(best<float.PositiveInfinity)return true;
            return SurfaceContact(surface,a,b,radius,out point,out normal,out depth);
        }

        // Concave open wound strips can have no penetration volume. Verify actual surface intersections
        // around the capsule instead; a hit must lie within its swept radius and on the contacted face.
        bool SurfaceContact(MeshCollider surface,Vector3 a,Vector3 b,float radius,out Vector3 point,out Vector3 normal,out float depth)
        {
            point=normal=default;depth=0;
            Vector3 axis=b-a;
            for(int sample=0;sample<3;sample++)
            {
                Vector3 center=Vector3.Lerp(a,b,sample*.5f);
                foreach(var localDirection in ContactRays)
                {
                    Vector3 direction=owner.Access.Frame.TransformDirection(localDirection);
                    if(!surface.Raycast(new Ray(center+direction*(radius+.001f),-direction),out var hit,radius*2+.002f))continue;
                    float t=axis.sqrMagnitude>1e-10f?Mathf.Clamp01(Vector3.Dot(hit.point-a,axis)/axis.sqrMagnitude):.5f;
                    Vector3 closest=Vector3.Lerp(a,b,t);
                    float distance=Vector3.Distance(closest,hit.point),penetration=radius-distance;
                    if(penetration<=depth||Vector3.Dot(closest-hit.point,hit.normal)<-.001f)continue;
                    point=hit.point;normal=hit.normal;depth=penetration;
                }
            }
            return depth>0;
        }

        static Quaternion BoneRotation(Vector3 a, Vector3 b) => (b - a).sqrMagnitude > 1e-10f ? Quaternion.FromToRotation(Vector3.forward, (b - a).normalized) : Quaternion.identity;
        static Bounds SegmentBounds(Vector3 a, Vector3 b, float radius) { var bounds = new Bounds(a, Vector3.one * radius * 2); bounds.Encapsulate(b + Vector3.one * radius); bounds.Encapsulate(b - Vector3.one * radius); return bounds; }
        static bool Finite(Vector3 p) => !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        float PullLimit(Surface surface) => Mathf.Min(surface.skin ? settings.skinPullLimit : settings.organPullLimit,settings.influenceRadius*MaximumDisplacementToRadius);
        void CountHooks() { ActiveHooks = 0; foreach (var contact in contacts) if (contact != null && contact.hooked) ActiveHooks++; }
        void SetFrozen(bool value) { foreach (var surface in surfaces) if (surface.tissue) surface.tissue.FreezeContactDeformation = value; }
        public void ReleaseAll() { Array.Clear(contacts, 0, contacts.Length); ActiveHooks = 0; }
        public void Reset() { ReleaseAll(); SetFrozen(false); }
        public void Suspend() { ReleaseAll(); SetFrozen(true); }
        public void LateTick() { if (!disposed && Running) owner.Access.RefreshRetractionRim(); }

        public void Dispose()
        {
            if (disposed) return;
            Reset(); disposed = true;
            foreach (var surface in surfaces)
                if (surface.ownTissue && surface.tissue) { owner.cuttingSystem.UnregisterTissue(surface.tissue); UnityEngine.Object.Destroy(surface.tissue); }
            if (probe) UnityEngine.Object.Destroy(probe.gameObject);
            if (elasticity) UnityEngine.Object.Destroy(elasticity);
        }
    }
}
