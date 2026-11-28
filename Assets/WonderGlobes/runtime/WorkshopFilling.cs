using UnityEngine;

namespace WonderGlobes
{
    public sealed partial class WorkshopGame
    {
        private const int grainCapacity = 512;
        private const float grainFloor = .080f;
        private const float grainCeiling = .260f;
        private const float jarMouthHeight = .116f;

        [SerializeField, Min(.1f)] private float pourRate = .62f;
        [SerializeField, Min(.3f)] private float settleTime = 2.1f;
        [SerializeField, Min(.001f)] private float shakeSensitivity = .006f;

        private readonly ParticleSystem.Particle[] grains = new ParticleSystem.Particle[grainCapacity];
        private readonly ParticleSystem.Particle[] streamParticles = new ParticleSystem.Particle[96];
        private readonly FallingGrain[] stream = new FallingGrain[96];
        private ParticleSystem interior;
        private ParticleSystem streamSystem;
        private ParticleSystemRenderer interiorRenderer;
        private ParticleSystemRenderer streamRenderer;
        private int grainCount;
        private float shakeEnergy;
        private Vector2 shakeOffset;
        private float nextGrain;
        private int grainIndex;
        private bool pouring;
        private bool deposited;
        private float jarAngle;
        private Transform jarLid;
        private Vector3 lidPosition;
        private Quaternion lidRotation;
        private Vector3 pourLanding;
        private float swirl;
        private float swirlDirection = 1f;

        public bool Pouring => pouring;
        public float ShakeEnergy => shakeEnergy;

        private struct FallingGrain
        {
            internal Vector3 from;
            internal Vector3 to;
            internal float age;
            internal float duration;
            internal Color tint;
            internal float size;
        }

        private struct GrainStyle
        {
            internal Color tint;
            internal Color bed;
            internal int kind;
            internal float size;
            internal float flow;
            internal float speed;
            internal float lift;
        }

        private static GrainStyle Style(Theme theme) => theme switch
        {
            Theme.Night => new GrainStyle { tint = new Color(1f, .74f, .38f), bed = new Color(.34f, .40f, .57f), kind = 1,
                size = .0048f, flow = 167f, speed = .75f, lift = 1f },
            Theme.Sand => new GrainStyle { tint = new Color(.88f, .68f, .43f), bed = new Color(.71f, .54f, .34f), kind = 2,
                size = .0034f, flow = 218f, speed = 1.28f, lift = .64f },
            Theme.Sea => new GrainStyle { tint = new Color(.55f, .87f, .84f), bed = new Color(.24f, .49f, .49f), kind = 3,
                size = .0044f, flow = 155f, speed = 1.02f, lift = .83f },
            _ => new GrainStyle { tint = new Color(.90f, .96f, 1f), bed = new Color(.75f, .82f, .86f),
                size = .0051f, flow = 195f, speed = .86f, lift = 1f }
        };

        private void SetUpFilling()
        {
            interior = MakeGrains("globeGrains", globe.transform, grainCapacity);
            streamSystem = MakeGrains("pourStream", transform, stream.Length);
            interiorRenderer = interior.GetComponent<ParticleSystemRenderer>();
            streamRenderer = streamSystem.GetComponent<ParticleSystemRenderer>();
        }

        private ParticleSystem MakeGrains(string name, Transform parent, int capacity)
        {
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            var system = node.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var renderer = node.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = grainMaterial;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = .025f;
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV
            });
            system.Play();
            system.Pause();
            return system;
        }

        private bool OverOpenGlobe(WorkshopTarget target) => target != null && held?.Part?.slot == Slot.Filling &&
            Assembly.CanPlace(held.Part, Slot.Filling) &&
            (target == sockets[(int)Slot.Filling] || target.transform.IsChildOf(globe.transform));

        private void BeginPour()
        {
            pouring = true;
            deposited = false;
            var lid = held.transform.Find("lid");
            if (lid != jarLid && lid != null)
            {
                RestoreLid();
                jarLid = lid;
                lidPosition = lid.localPosition;
                lidRotation = lid.localRotation;
            }

            pourLanding = new Vector3(0, grainFloor, -.115f);
            float best = float.NegativeInfinity;
            for (int index = 0; index < 12; index++)
            {
                float angle = index * Mathf.PI / 6f;
                var point = new Vector3(Mathf.Sin(angle) * .114f, grainFloor, -Mathf.Cos(angle) * .114f);
                float clearance = FigurineClearance(point);
                if (clearance <= best) continue;
                pourLanding = point;
                best = clearance;
            }

            nextGrain = 0f;
            SetGrainKind(streamRenderer, Style(held.Part.themes).kind);
        }

        private void EndPour()
        {
            if (!pouring) return;
            pouring = false;
            if (!deposited) return;
            var mixture = held.Part;
            ReturnHeld(false);
            if (!Revised && (mixture.themes & Current.interruptOnFill) != 0)
            {
                Revised = true;
                WriteNotebook();
                Focus(windowView);
                Dialogue = Dialogue.Amendment;
            }
        }

        private Pose PourPose()
        {
            Vector3 direction = new Vector3(pourLanding.x, 0f, pourLanding.z).normalized;
            Vector3 nearSide = globe.transform.TransformDirection(direction);
            var rotation = Quaternion.AngleAxis(114f * jarAngle, Vector3.Cross(Vector3.up, -nearSide)) * globe.Home.rotation;
            var mouth = globe.transform.TransformPoint(pourLanding + direction * .044f + Vector3.up * .202f);
            return new Pose(mouth - rotation * (Vector3.up * jarMouthHeight), rotation);
        }

        private void Stir(Vector2 delta)
        {
            shakeEnergy = Mathf.Clamp01(shakeEnergy + delta.magnitude * shakeSensitivity * 1080f / Mathf.Max(540, Screen.height));
            shakeOffset += delta * (.00041f * 1080f / Mathf.Max(540, Screen.height));
            shakeOffset = Vector2.ClampMagnitude(shakeOffset, .051f);
            if (Mathf.Abs(delta.x) > 1f) swirlDirection = Mathf.Lerp(swirlDirection, Mathf.Sign(delta.x), .36f);
        }

        private void UpdateFilling()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            jarAngle = Mathf.MoveTowards(jarAngle, pouring ? 1f : 0f, dt * 5.6f);
            if (jarLid != null)
            {
                jarLid.SetLocalPositionAndRotation(lidPosition + new Vector3(.043f, .025f, .028f) * jarAngle,
                    lidRotation * Quaternion.Euler(100f * jarAngle, 0, 0));
                if (jarAngle == 0f && !pouring) RestoreLid();
            }

            if (pouring && jarAngle >= .65f)
            {
                var part = held.Part;
                bool adding = Assembly[Slot.Filling] != part || Assembly.FillingAmount < 1f;
                if (adding)
                {
                    Assembly.Pour(part, pourRate * dt);
                    deposited = true;
                    ApplyFill();
                    EmitStream(Style(part.themes), dt);
                }
            }

            int visibleStream = 0;
            for (int index = 0; index < stream.Length; index++)
            {
                ref var grain = ref stream[index];
                if (grain.age >= grain.duration) continue;
                grain.age += dt;
                float progress = Mathf.Clamp01(grain.age / grain.duration);
                var position = Vector3.Lerp(grain.from, grain.to, progress);
                position.y = Mathf.Lerp(grain.from.y, grain.to.y, progress * progress);
                var tint = grain.tint;
                tint.a *= Mathf.Clamp01((1f - progress) * 7f);
                streamParticles[visibleStream++] = RenderGrain(position, grain.size, index * 29f + progress * 85f, tint);
            }
            streamSystem.SetParticles(streamParticles, visibleStream);

            shakeEnergy = Mathf.MoveTowards(shakeEnergy, 0f, dt / SettleDuration);
            shakeOffset = Vector2.Lerp(shakeOffset, Vector2.zero, 1f - Mathf.Exp(-dt * 12f));
            var fill = Assembly[Slot.Filling];
            if (fill != null && globe.gameObject.activeSelf && shakeEnergy > 0f)
                DrawSwirl(Style(fill.themes), dt);
            else if (interior.particleCount != 0)
                interior.Clear();
        }

        private float SettleDuration => settleTime * (Assembly[Slot.Filling]?.themes == Theme.Sand ? .91f : 1.36f);

        private void EmitStream(GrainStyle style, float dt)
        {
            nextGrain += dt * style.flow;
            Vector3 mouth = held.transform.TransformPoint(Vector3.up * jarMouthHeight);
            Vector3 spreadAxis = Vector3.Cross(Vector3.up, globe.transform.TransformDirection(pourLanding)).normalized;
            while (nextGrain >= 1f)
            {
                nextGrain -= 1f;
                int serial = grainIndex++;
                float angle = serial * 2.39996f;
                float spread = Mathf.Sin(angle) * (.003f + Unit(serial) * .016f);
                var destination = pourLanding + globe.transform.InverseTransformDirection(spreadAxis) * (spread * 1.4f);
                stream[serial % stream.Length] = new FallingGrain
                {
                    from = transform.InverseTransformPoint(mouth + spreadAxis * spread * .46f),
                    to = transform.InverseTransformPoint(globe.transform.TransformPoint(destination)),
                    duration = (.29f + Unit(serial + 13) * .16f) / style.speed,
                    tint = style.tint,
                    size = style.size * (.88f + Unit(serial + 37) * .72f) * 1.15f
                };
            }
        }

        private void DrawSwirl(GrainStyle style, float dt)
        {
            swirl += dt * (1.04f + 3.45f * shakeEnergy) * style.speed * (.24f + swirlDirection * .76f);
            float air = Mathf.Pow(shakeEnergy, .8f) * style.lift;
            float visibility = Mathf.SmoothStep(0f, 1f, shakeEnergy * 4.2f);
            int visible = 0;
            for (int index = 0; index < grainCount; index++)
            {
                float seed = Unit(index * 37);
                float phase = swirl * (.58f + seed * .58f) + index * 2.39996f;
                float rise = .07f + .67f * Mathf.Pow(Unit(index * 93 + 109), 1.13f);
                float ribbon = Mathf.Sin(phase * 1.13f + rise * 4.6f);
                float height = grainFloor + (grainCeiling - grainFloor) * air * Mathf.Clamp01(rise + ribbon * .18f);
                float radius = DomeRadius(height) * Mathf.Sqrt(.26f + seed * .70f) *
                    (.87f + .12f * Mathf.Sin(phase * 1.64f + rise * 3f));
                Vector3 position = new(Mathf.Cos(phase) * radius, height, Mathf.Sin(phase) * radius);
                float clearance = FigurineClearance(position);
                if (clearance <= .001f) continue;

                float twinkle = Mathf.Pow(Mathf.Abs(Mathf.Sin(phase * 1.53f + seed * 9f)), style.kind == 1 ? 8f : 4f);
                var tint = Color.Lerp(style.tint * .76f, style.tint, seed * .75f + twinkle * .25f);
                float fade = Mathf.Clamp01((height - grainFloor) * 93f);
                tint.a = visibility * fade * (.43f + seed * .31f + twinkle * .18f) * Mathf.Clamp01(clearance * 92f);
                float size = style.size * (.48f + seed * .70f + twinkle * .33f) * 1.25f;
                grains[visible++] = RenderGrain(position, size, index * 31f + phase * (18f + seed * 19f), tint);
            }
            interior.SetParticles(grains, visible);
        }

        internal static float DomeRadius(float height)
        {
            float rise = Mathf.Max(0f, height - .111f) / .164f;
            return .143f * Mathf.Sqrt(Mathf.Max(0f, 1f - rise * rise)) - .003f;
        }

        private float FigurineClearance(Vector3 globeLocal)
        {
            Vector3 worldPoint = globe.transform.TransformPoint(globeLocal);
            float clearance = 1f;
            for (Slot slot = Slot.Center; slot <= Slot.Accent; slot++)
            {
                var part = Assembly[slot];
                if (part == null) continue;
                var piece = pieces[part];
                if (held == piece) continue;
                var box = (BoxCollider)piece.hitbox;
                Vector3 point = piece.transform.InverseTransformPoint(worldPoint) - box.center;
                Vector3 half = box.size * .48f;
                float margin = Mathf.Max(Mathf.Abs(point.x) - half.x,
                    Mathf.Max(Mathf.Abs(point.y) - half.y, Mathf.Abs(point.z) - half.z));
                clearance = Mathf.Min(clearance, margin);
            }
            return clearance;
        }

        private static ParticleSystem.Particle RenderGrain(Vector3 at, float size, float angle, Color tint) => new()
        {
            position = at, startSize = size, rotation = angle, startColor = tint, startLifetime = 1f, remainingLifetime = 1f
        };

        private static float Unit(int seed) => ((uint)seed * 2654435761u & 65535u) / 65535f;

        private void ApplyFill()
        {
            var fill = Assembly[Slot.Filling];
            float amount = Assembly.FillingAmount;
            ground.enabled = fill != null;
            grainCount = Mathf.CeilToInt(grainCapacity * amount);
            if (fill == null)
            {
                interior.Clear();
                return;
            }

            var style = Style(fill.themes);
            SetGrainKind(interiorRenderer, style.kind);
            appearance.Clear();
            appearance.SetColor("_BaseColor", style.bed);
            appearance.SetFloat("_GrainKind", style.kind);
            appearance.SetFloat("_FillAmount", amount);
            appearance.SetVector("_CenterShadow", ContactShadow(Slot.Center));
            appearance.SetVector("_AccentShadow", ContactShadow(Slot.Accent));
            ground.SetPropertyBlock(appearance);
        }

        private void SetGrainKind(ParticleSystemRenderer renderer, int kind)
        {
            appearance.Clear();
            appearance.SetFloat("_GrainKind", kind);
            renderer.SetPropertyBlock(appearance);
        }

        private Vector4 ContactShadow(Slot slot)
        {
            var part = Assembly[slot];
            if (part == null) return Vector4.zero;
            var piece = pieces[part];
            var point = ground.transform.InverseTransformPoint(piece.transform.position);
            return new Vector4(point.x, point.z, Footprint(piece) * 1.17f, 1f);
        }

        private void RestoreLid()
        {
            if (jarLid == null) return;
            jarLid.SetLocalPositionAndRotation(lidPosition, lidRotation);
            jarLid = null;
        }

        private void ResetFilling()
        {
            pouring = deposited = false;
            RestoreLid();
            shakeEnergy = swirl = jarAngle = 0f;
            shakeOffset = Vector2.zero;
            swirlDirection = 1f;
            System.Array.Clear(stream, 0, stream.Length);
            streamSystem.Clear();
        }
    }
}
