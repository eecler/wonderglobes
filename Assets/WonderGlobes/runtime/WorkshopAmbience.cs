using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WonderGlobes
{
    [ExecuteAlways]
    public sealed class WorkshopAmbience : MonoBehaviour
    {
        [Serializable]
        private struct Lighting
        {
            public Light source;
            public Color dayColor;
            public Color nightColor;
            public float dayIntensity;
            public float nightIntensity;

            public void Apply(float amount)
            {
                if (source == null) return;
                source.color = Color.Lerp(dayColor, nightColor, amount);
                source.intensity = Mathf.Lerp(dayIntensity, nightIntensity, amount);
            }
        }

        [Serializable]
        private struct Traffic
        {
            public Transform car;
            public float speed;
            public float startX;

            public void Move(double seconds)
            {
                const float span = 16f;
                if (car == null) return;
                var position = car.localPosition;
                float distance = (float)((startX + span * .5f + seconds * speed) % span);
                position.x = Mathf.Repeat(distance, span) - span * .5f;
                car.localPosition = position;
            }
        }

        private static readonly int nightProperty = Shader.PropertyToID("_Night");

        [SerializeField, Range(0, 1)] private float night;
        [SerializeField] private Color dayAmbient;
        [SerializeField] private Color nightAmbient;
        [SerializeField] private Lighting[] lights = Array.Empty<Lighting>();
        [SerializeField] private Renderer[] streetSurfaces = Array.Empty<Renderer>();
        [SerializeField] private Traffic[] traffic = Array.Empty<Traffic>();
        private MaterialPropertyBlock shade;
        private float applied = -1f;
        private double trafficStartedAt;

        public float Night
        {
            get => night;
            set
            {
                night = Mathf.Clamp01(value);
                ApplyLight();
            }
        }

        private void OnEnable()
        {
            trafficStartedAt = Time.timeAsDouble;
            ApplyLight();
        }

        private void Update()
        {
            if (!Mathf.Approximately(night, applied))
                ApplyLight();
            if (!Application.IsPlaying(gameObject)) return;
            foreach (var lane in traffic)
                lane.Move(Time.timeAsDouble - trafficStartedAt);
        }

        private void ApplyLight()
        {
            if (gameObject.scene != SceneManager.GetActiveScene()) return;
            applied = night;
            RenderSettings.ambientLight = Color.Lerp(dayAmbient, nightAmbient, night);
            foreach (var light in lights)
                light.Apply(night);

            shade ??= new MaterialPropertyBlock();
            foreach (var surface in streetSurfaces)
            {
                if (surface == null) continue;
                surface.GetPropertyBlock(shade);
                shade.SetFloat(nightProperty, night);
                surface.SetPropertyBlock(shade);
            }
        }
    }
}
