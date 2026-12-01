using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Surgery
{
    public enum BloodFlow { None, AutomaticVessel, Venous, Arterial, Oozing }

    /// <summary>Bounded Quest effect: pooled mesh droplets, short liquid streams and batched wet marks.</summary>
    [DisallowMultipleComponent]
    public sealed class SurgeryBloodSystem : MonoBehaviour
    {
        [Header("Quest budgets (allocated once when play starts)")]
        [Range(1, 12)] public int maximumWounds = 6;
        [Range(16, 256)] public int particlesPerWound = 96;
        [Range(8, 96)] public int maximumSurfaceMarks = 48;
        [Range(1, 8)] public int maximumMarksPerFrame = 3;
        [Header("Appearance in world metres")]
        [Range(0, 2)] public float intensity = 1;
        [Range(40, 140)] public float heartRate = 72;
        [Range(0.1f, 2)] public float arterialSpeed = 0.9f;
        [Range(0.02f, 0.5f)] public float venousSpeed = 0.16f;
        [Range(0.0005f, 0.004f)] public float dropletDiameter = 0.0016f;
        [Range(0.003f, 0.04f)] public float maximumMarkRadius = 0.025f;
        [Min(0.002f)] public float woundMergeDistance = 0.012f;
        [Tooltip("0 keeps wounds bleeding until StopBleeding/StopAllBleeding is called. A nonzero duration is a visual timer, not clotting physiology.")]
        [Min(0)] public float bleedingDuration;
        [Min(5)] public float surfaceMarkLifetime = 120;
        [Tooltip("Use environment/anatomy layers; exclude hands and tools when they have dedicated layers. Dynamic colliders are ignored.")]
        public LayerMask collisionMask = Physics.DefaultRaycastLayers;
        [Header("Optional material overrides (defaults load from Resources/SurgeryBlood)")]
        public Material liquidMaterial;
        public Material surfaceMaterial;

        public int ActiveWounds { get; private set; }
        public int ActiveSurfaceMarks => marks != null ? marks.ActiveCount : 0;
        public int LiveParticles
        {
            get { int count = 0; if (wounds != null) foreach (var w in wounds) if(w.particles) count += w.particles.particleCount; return count; }
        }

        sealed class Wound
        {
            public ParticleSystem particles;
            public CuttableTissue tissue;
            public Transform anchor;
            public Vector3 localPoint, localNormal;
            public BloodFlow flow;
            public float strength, started, emissionCarry, drainUntil;
            public bool occupied, emitting;
        }

        const int StreamSides = 6, StreamSegments = 7;
        const float DropletLifetime = 0.8f;
        static readonly Color ArterialColor = new Color(0.39f, 0.012f, 0.019f, 1);
        static readonly Color VenousColor = new Color(0.22f, 0.006f, 0.013f, 1);
        readonly List<ParticleCollisionEvent> collisionEvents = new List<ParticleCollisionEvent>(128);
        Wound[] wounds;
        Transform effectsRoot;
        BloodSurfaceMarks marks;
        Mesh dropletMesh, streamMesh;
        Vector3[] streamVertices, streamNormals;
        Color[] streamColors;
        int[] streamIndices;
        float nextStreamUpdate;
        int markFrame = -1, marksThisFrame;

        /// <summary>Explicit profile settings win. Generic vessel materials default to a restrained venous flow.</summary>
        public static BloodFlow ResolveFlow(BloodFlow setting, string materialName, string objectName)
        {
            if (setting != BloodFlow.AutomaticVessel) return setting;
            string material = (materialName ?? "").ToLowerInvariant();
            string target = (objectName ?? "").ToLowerInvariant();
            bool Contains(string value, string token) => value.IndexOf(token, StringComparison.Ordinal) >= 0;
            if (Contains(material, "arter") || Contains(material, "aorta")) return BloodFlow.Arterial;
            if (Contains(material, "vein") || Contains(material, "venous") || Contains(material, "vena")) return BloodFlow.Venous;
            if (Contains(target, "arter") || Contains(target, "aorta")) return BloodFlow.Arterial;
            return BloodFlow.Venous;
        }

        void Awake() { if (Application.isPlaying) Initialize(); }
        bool Initialize()
        {
            if (wounds != null) return true;
            if (!liquidMaterial) liquidMaterial = Resources.Load<Material>("SurgeryBlood/Blood Liquid");
            if (!surfaceMaterial) surfaceMaterial = Resources.Load<Material>("SurgeryBlood/Blood Surface");
            if (!liquidMaterial || !surfaceMaterial)
            {
                Debug.LogError("Surgery blood materials are missing from Resources/SurgeryBlood.", this);
                enabled = false; return false;
            }
            effectsRoot = new GameObject("Blood Effects (pooled)").transform;
            effectsRoot.SetParent(transform, false);
            // Effect meshes use world coordinates, independent of the manager's placement/scale.
            effectsRoot.SetParent(null, true);
            effectsRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity); effectsRoot.localScale = Vector3.one;
            dropletMesh = CreateDropletMesh();
            wounds = new Wound[Mathf.Clamp(maximumWounds, 1, 12)];
            for (int i = 0; i < wounds.Length; i++) wounds[i] = CreateWound(i);
            marks = new BloodSurfaceMarks(effectsRoot, surfaceMaterial, Mathf.Clamp(maximumSurfaceMarks, 8, 96));
            CreateStreams();
            return true;
        }

        Wound CreateWound(int index)
        {
            var go = new GameObject("Blood droplets " + index); go.transform.SetParent(effectsRoot, false);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Clamp(particlesPerWound, 16, 256); main.startLifetime = DropletLifetime;
            main.startSpeed = 0; main.startSize = dropletDiameter; main.gravityModifier = 1;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var collision = ps.collision;
            collision.enabled = true; collision.type = ParticleSystemCollisionType.World; collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.High;
            collision.collidesWith = collisionMask; collision.enableDynamicColliders = false;
            collision.maxCollisionShapes = 32; collision.radiusScale = 0.6f;
            collision.bounce = 0; collision.dampen = 1; collision.lifetimeLoss = 1; collision.sendCollisionMessages = true;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = dropletMesh; renderer.sharedMaterial = liquidMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            go.AddComponent<BloodDropletCollision>().Initialize(this, ps);
            go.SetActive(false);
            return new Wound { particles = ps };
        }

        /// <summary>Called only after CuttableTissue successfully uploads a committed cut, including worker results.</summary>
        public bool RegisterCut(CuttableTissue tissue, CutSurface surface, TissueProfile profile, Material material)
        {
            if (!isActiveAndEnabled || !tissue || !profile || intensity <= 0 || profile.bleedingMultiplier <= 0) return false;
            var flow = ResolveFlow(profile.bloodFlow, material ? material.name : "", tissue.name);
            if (flow == BloodFlow.None || !Initialize()) return false;
            var point = tissue.transform.TransformPoint(surface.point);
            foreach (var w in wounds)
                if (w.occupied && w.emitting && w.anchor == tissue.transform && w.flow == flow &&
                    (w.anchor.TransformPoint(w.localPoint)-point).sqrMagnitude <= woundMergeDistance*woundMergeDistance)
                { w.started = Time.time; return false; }
            Wound wound = null;
            foreach (var candidate in wounds) if (!candidate.occupied) { wound = candidate; break; }
            if (wound == null) return false;
            wound.anchor = tissue.transform; wound.tissue = tissue;
            wound.localPoint = surface.point; wound.localNormal = surface.normal.sqrMagnitude > 1e-10f ? surface.normal.normalized : Vector3.up;
            wound.flow = flow; wound.strength = Mathf.Clamp(profile.bleedingMultiplier, 0, 2);
            wound.started = Time.time; wound.emissionCarry = 0; wound.occupied = wound.emitting = true;
            wound.particles.gameObject.SetActive(true); wound.particles.Play(); ActiveWounds++;
            var normal = WorldNormal(wound);
            marks.Add(tissue.transform, tissue.GetComponent<MeshCollider>(), point, normal, ColorFor(flow),
                Mathf.Min(maximumMarkRadius, 0.004f), maximumMarkRadius, surfaceMarkLifetime);
            Emit(wound, point, normal, 1, 3);
            return true;
        }

        static Vector3 WorldNormal(Wound w) => w.anchor.worldToLocalMatrix.transpose.MultiplyVector(w.localNormal).normalized;
        static Color ColorFor(BloodFlow flow) => flow == BloodFlow.Arterial ? ArterialColor : VenousColor;
        float Pulse(Wound w)
        {
            float phase = Mathf.Repeat((Time.time-w.started)*heartRate/60f, 1);
            return w.flow == BloodFlow.Arterial ? Mathf.Pow(Mathf.Max(0, Mathf.Sin(phase*Mathf.PI)), 6) : 1;
        }
        float Strength(Wound w)
        {
            float fade = bleedingDuration > 0 ? Mathf.Clamp01((bleedingDuration-(Time.time-w.started))/Mathf.Min(5, bleedingDuration)) : 1;
            return w.strength * intensity * fade;
        }
        Vector3 Velocity(Wound w, Vector3 normal, float pulse)
        {
            var gravity = Physics.gravity.sqrMagnitude > 0.001f ? Physics.gravity.normalized : Vector3.down;
            if (w.flow == BloodFlow.Arterial) return normal * arterialSpeed * Mathf.Lerp(0.25f, 1, pulse);
            return (normal*0.55f+gravity*0.45f).normalized * venousSpeed * (w.flow == BloodFlow.Oozing ? 0.35f : 1);
        }
        void Emit(Wound w, Vector3 point, Vector3 normal, float pulse, int count)
        {
            var velocity = Velocity(w, normal, pulse);
            var color = ColorFor(w.flow);
            for (int i = 0; i < count; i++)
            {
                var particle = new ParticleSystem.EmitParams
                {
                    position = point + normal*0.0008f + UnityEngine.Random.insideUnitSphere*0.00035f,
                    velocity = velocity + UnityEngine.Random.insideUnitSphere*velocity.magnitude*0.08f,
                    startSize = dropletDiameter*UnityEngine.Random.Range(0.65f, 1.25f),
                    startLifetime = DropletLifetime*UnityEngine.Random.Range(0.65f, 1),
                    startColor = color
                };
                w.particles.Emit(particle, 1);
            }
        }

        void Update()
        {
            if (wounds == null) return;
            foreach (var w in wounds)
            {
                if (!w.occupied) continue;
                // Detached effect roots may be destroyed before their owner when a scene unloads.
                if (!w.particles) { Stop(w); w.occupied=false; w.anchor=null; w.tissue=null; continue; }
                if (w.emitting && (!w.anchor || !w.anchor.gameObject.activeInHierarchy || !w.tissue || !w.tissue.enabled || !w.tissue.meshRenderer || !w.tissue.meshRenderer.enabled ||
                    (bleedingDuration > 0 && Time.time-w.started >= bleedingDuration))) Stop(w);
                if (!w.emitting)
                {
                    if (Time.time >= w.drainUntil && w.particles.particleCount == 0)
                    { w.occupied = false; w.anchor = null; w.tissue = null; w.particles.gameObject.SetActive(false); }
                    continue;
                }
                // Keep the already-warmed source collider available after the scalpel leaves.
                if (w.tissue.HasBodyCollider) w.tissue.lastCollisionUse = Time.time;
                var point = w.anchor.TransformPoint(w.localPoint); var normal = WorldNormal(w);
                float pulse = Pulse(w), strength = Strength(w);
                float rate = w.flow == BloodFlow.Arterial ? Mathf.Lerp(12, 90, pulse) : w.flow == BloodFlow.Oozing ? 8 : 30;
                w.emissionCarry = Mathf.Min(w.emissionCarry + rate*strength*Mathf.Min(Time.deltaTime, 0.05f), 8);
                int count = Mathf.FloorToInt(w.emissionCarry); w.emissionCarry -= count;
                count = Mathf.Min(count, w.particles.main.maxParticles-w.particles.particleCount);
                if (count > 0) Emit(w, point, normal, pulse, count);
            }
            if (Time.time >= nextStreamUpdate)
            { UpdateStreams(); marks.Tick(Time.time); nextStreamUpdate = Time.time + 1f/30; }
        }

        void Stop(Wound wound)
        {
            if (!wound.emitting) return;
            wound.emitting = false; wound.drainUntil = Time.time + DropletLifetime;
            ActiveWounds = Mathf.Max(0, ActiveWounds-1);
        }
        /// <summary>Hemostasis hook for a future clamp, cautery or treatment tool.</summary>
        public void StopBleeding(CuttableTissue tissue)
        { if (wounds != null) foreach (var w in wounds) if (w.tissue == tissue) Stop(w); }
        public void StopAllBleeding()
        { if (wounds != null) foreach (var w in wounds) Stop(w); }
        [ContextMenu("Clear blood effects")]
        public void ClearBlood()
        {
            if (wounds != null) foreach (var w in wounds)
            {
                if(w.particles) { w.particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); w.particles.gameObject.SetActive(false); }
                w.occupied = w.emitting = false; w.anchor = null; w.tissue = null;
            }
            ActiveWounds = 0; marks?.Clear();
            if (streamMesh) { Array.Clear(streamVertices, 0, streamVertices.Length); streamMesh.vertices = streamVertices; }
        }
        void OnDisable() { ClearBlood(); if (effectsRoot) effectsRoot.gameObject.SetActive(false); }
        void OnEnable() { if (effectsRoot) effectsRoot.gameObject.SetActive(true); }

        internal void ReceiveCollisions(ParticleSystem particles, GameObject target)
        {
            if (!isActiveAndEnabled || marks == null || !target) return;
            if (markFrame != Time.frameCount) { markFrame = Time.frameCount; marksThisFrame = 0; }
            if (marksThisFrame >= maximumMarksPerFrame) return;
            var collider = target.GetComponent<Collider>();
            if (!collider || collider.isTrigger || collider.attachedRigidbody) return;
            int count = particles.GetCollisionEvents(target, collisionEvents);
            for (int i = 0; i < count && marksThisFrame < maximumMarksPerFrame; i++)
            {
                var hit = collisionEvents[i];
                marks.Add(target.transform, collider, hit.intersection, hit.normal, VenousColor,
                    dropletDiameter*1.8f, maximumMarkRadius, surfaceMarkLifetime);
                marksThisFrame++;
            }
        }

        void CreateStreams()
        {
            int verticesPerStream = (StreamSegments+1)*StreamSides;
            streamVertices = new Vector3[wounds.Length*verticesPerStream]; streamNormals = new Vector3[streamVertices.Length];
            streamColors = new Color[streamVertices.Length]; streamIndices = new int[wounds.Length*StreamSegments*StreamSides*6];
            int index = 0;
            for (int w = 0; w < wounds.Length; w++) for (int segment = 0; segment < StreamSegments; segment++) for (int side = 0; side < StreamSides; side++)
            {
                int a = w*verticesPerStream+segment*StreamSides+side, b = w*verticesPerStream+segment*StreamSides+(side+1)%StreamSides;
                streamIndices[index++] = a; streamIndices[index++] = b; streamIndices[index++] = a+StreamSides;
                streamIndices[index++] = b; streamIndices[index++] = b+StreamSides; streamIndices[index++] = a+StreamSides;
            }
            streamMesh = new Mesh { name = "Pooled blood streams" }; streamMesh.MarkDynamic();
            streamMesh.vertices = streamVertices; streamMesh.triangles = streamIndices;
            var go = new GameObject("Blood streams (batched)"); go.transform.SetParent(effectsRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = streamMesh;
            var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = liquidMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
        }
        void UpdateStreams()
        {
            bool hasBounds = false; var bounds = new Bounds();
            for (int w = 0; w < wounds.Length; w++)
            {
                var wound = wounds[w]; bool active = wound.emitting && wound.anchor;
                var point = active ? wound.anchor.TransformPoint(wound.localPoint) : Vector3.zero;
                var normal = active ? WorldNormal(wound) : Vector3.up;
                float pulse = active ? Pulse(wound) : 0, strength = active ? Strength(wound) : 0;
                var velocity = active ? Velocity(wound, normal, pulse) : Vector3.zero;
                float flight = wound.flow == BloodFlow.Arterial ? 0.045f : 0.035f;
                float radius = active ? dropletDiameter*0.36f*Mathf.Sqrt(strength)*(wound.flow == BloodFlow.Arterial ? Mathf.Lerp(0.5f, 1, pulse) : 1) : 0;
                for (int segment = 0; segment <= StreamSegments; segment++)
                {
                    float fraction = segment/(float)StreamSegments, time = fraction*flight;
                    var center = point+normal*0.0008f+velocity*time+Physics.gravity*(0.5f*time*time);
                    var direction = (velocity+Physics.gravity*time).normalized;
                    if (direction.sqrMagnitude < 0.5f) direction = normal;
                    var tangent = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    var bitangent = Vector3.Cross(direction, tangent);
                    for (int side = 0; side < StreamSides; side++)
                    {
                        float angle = side*Mathf.PI*2/StreamSides;
                        var radial = tangent*Mathf.Cos(angle)+bitangent*Mathf.Sin(angle);
                        int index = (w*(StreamSegments+1)+segment)*StreamSides+side;
                        streamVertices[index] = active ? center+radial*radius*Mathf.Lerp(1, 0.3f, fraction) : Vector3.zero;
                        streamNormals[index] = radial; streamColors[index] = ColorFor(wound.flow);
                    }
                    if (active) { if (!hasBounds) { bounds = new Bounds(center, Vector3.one*0.01f); hasBounds = true; } else bounds.Encapsulate(center); }
                }
            }
            streamMesh.vertices = streamVertices; streamMesh.normals = streamNormals; streamMesh.colors = streamColors;
            bounds.Expand(0.01f); streamMesh.bounds = bounds;
        }

        static Mesh CreateDropletMesh()
        {
            const int sides = 8, rings = 4;
            var vertices = new Vector3[(rings+1)*sides]; var normals = new Vector3[vertices.Length];
            var indices = new List<int>(sides*rings*6);
            for (int ring = 0; ring <= rings; ring++) for (int side = 0; side < sides; side++)
            {
                float latitude = ring*Mathf.PI/rings, longitude = side*Mathf.PI*2/sides;
                var normal = new Vector3(Mathf.Sin(latitude)*Mathf.Cos(longitude), Mathf.Cos(latitude), Mathf.Sin(latitude)*Mathf.Sin(longitude));
                int index = ring*sides+side; vertices[index] = normal*0.5f; normals[index] = normal;
                if (ring == rings) continue;
                int a = index, b = ring*sides+(side+1)%sides;
                if (ring > 0) { indices.Add(a); indices.Add(b); indices.Add(a+sides); }
                if (ring < rings-1) { indices.Add(b); indices.Add(b+sides); indices.Add(a+sides); }
            }
            var mesh = new Mesh { name = "Blood droplet (48 triangles)" };
            mesh.vertices = vertices; mesh.normals = normals; mesh.SetTriangles(indices, 0); mesh.RecalculateBounds();
            return mesh;
        }
        void OnDestroy()
        {
            marks?.Dispose();
            if (effectsRoot) Destroy(effectsRoot.gameObject);
            if (dropletMesh) Destroy(dropletMesh);
            if (streamMesh) Destroy(streamMesh);
        }
    }
}
