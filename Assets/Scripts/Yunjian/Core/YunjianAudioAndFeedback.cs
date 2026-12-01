using System.Collections.Generic;
using UnityEngine;
using Yunjian.Platform;

namespace Yunjian.Core
{
    /// <summary>
    /// 零包体开销的程序化中国风五声音阶音效 + 对象池世界飘字反馈（全平台/WebGL/小游戏零二进制增重）。
    /// 提供建城落子玉磬音、雷/水/火/水雷感电打击音、招财领奖和弦及轻触觉反馈，显著提升实机手感。
    /// </summary>
    public class YunjianAudioAndFeedback : MonoBehaviour
    {
        public static YunjianAudioAndFeedback Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioClip _clipBuild;
        private AudioClip _clipThunder;
        private AudioClip _clipWater;
        private AudioClip _clipFire;
        private AudioClip _clipCombo;
        private AudioClip _clipCelebrate;

        private class FloatItem
        {
            public GameObject Go;
            public TextMesh Mesh;
            public float Timer;
            public float Duration;
            public Vector3 Velocity;
            public Color BaseColor;
        }

        private readonly List<FloatItem> _floatPool = new List<FloatItem>();
        private Transform _floatRoot;
        private float _lastSfxTime;

        private void Awake()
        {
            Instance = this;
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.28f;

            var rootGo = new GameObject("FloatingFeedbackRoot");
            rootGo.transform.SetParent(transform, false);
            _floatRoot = rootGo.transform;

            BuildProceduralClips();
        }

        private void BuildProceduralClips()
        {
            // 中国五声音阶频率（宫商角徵羽：523.25 / 587.33 / 659.25 / 783.99 / 880.00 / 1046.50）
            _clipBuild = SynthesizeTone("yj_build", new[] { 523.25f, 659.25f }, 0.09f, 0.35f, false);
            _clipThunder = SynthesizeTone("yj_thunder", new[] { 880f, 587.33f }, 0.11f, 0.30f, true);
            _clipWater = SynthesizeTone("yj_water", new[] { 440f, 523.25f }, 0.10f, 0.22f, false);
            _clipFire = SynthesizeTone("yj_fire", new[] { 261.63f, 329.63f }, 0.12f, 0.28f, true);
            _clipCombo = SynthesizeTone("yj_combo", new[] { 659.25f, 880f, 1046.5f }, 0.18f, 0.42f, false);
            _clipCelebrate = SynthesizeTone("yj_celebrate", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.28f, 0.38f, false);
        }

        private static AudioClip SynthesizeTone(string clipName, float[] freqs, float durationSec, float amp, bool addSparkNoise)
        {
            const int sampleRate = 22050;
            int totalSamples = Mathf.Max(256, Mathf.RoundToInt(sampleRate * durationSec));
            float[] data = new float[totalSamples];
            int segLen = Mathf.Max(1, totalSamples / freqs.Length);

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                int seg = Mathf.Min(freqs.Length - 1, i / segLen);
                float env = Mathf.Exp(-5.5f * ((float)i / totalSamples));
                float wave = Mathf.Sin(2f * Mathf.PI * freqs[seg] * t);
                wave += 0.35f * Mathf.Sin(4f * Mathf.PI * freqs[seg] * t);
                if (addSparkNoise)
                {
                    float pseudo = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                    float noise = (pseudo - Mathf.Floor(pseudo)) * 2f - 1f;
                    wave = wave * 0.72f + noise * 0.28f;
                }
                data[i] = Mathf.Clamp(wave * env * amp, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(clipName, totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayBuildClick()
        {
            PlayClipThrottled(_clipBuild, 0.05f, 0.75f);
            PlatformServiceLocator.Current?.TriggerLightHaptic();
        }

        public void PlayBattleEffectSfx(string effectKind)
        {
            switch (effectKind)
            {
                case "combo_shock":
                case "combo_scorch":
                    PlayClipThrottled(_clipCombo, 0.09f, 1.0f);
                    break;
                case "thunder":
                    PlayClipThrottled(_clipThunder, 0.10f, 0.55f);
                    break;
                case "water":
                    PlayClipThrottled(_clipWater, 0.12f, 0.50f);
                    break;
                case "fire":
                    PlayClipThrottled(_clipFire, 0.12f, 0.55f);
                    break;
                case "shield":
                case "repair":
                case "reinforce":
                    PlayClipThrottled(_clipCelebrate, 0.15f, 0.90f);
                    break;
            }
        }

        public void PlayCelebrate()
        {
            PlayClipThrottled(_clipCelebrate, 0.12f, 1.0f);
        }

        private void PlayClipThrottled(AudioClip clip, float minGap, float volumeScale)
        {
            if (clip == null || _sfxSource == null) return;
            if (Time.unscaledTime - _lastSfxTime < minGap) return;
            _lastSfxTime = Time.unscaledTime;
            _sfxSource.PlayOneShot(clip, volumeScale);
        }

        public void SpawnWorldFloatText(Vector3 worldPos, string text, Color color, float duration = 0.85f, float scale = 0.11f)
        {
            if (_floatRoot == null || string.IsNullOrEmpty(text)) return;
            FloatItem item = null;
            for (int i = 0; i < _floatPool.Count; i++)
            {
                if (_floatPool[i].Timer <= 0f)
                {
                    item = _floatPool[i];
                    break;
                }
            }
            if (item == null && _floatPool.Count < 24)
            {
                var go = new GameObject("FloatTxt_" + _floatPool.Count);
                go.transform.SetParent(_floatRoot, false);
                var tm = go.AddComponent<TextMesh>();
                tm.alignment = TextAlignment.Center;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.fontSize = 36;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sortingOrder = 26000;
                item = new FloatItem { Go = go, Mesh = tm };
                _floatPool.Add(item);
            }
            if (item == null) return;

            item.Go.SetActive(true);
            item.Go.transform.position = worldPos + new Vector3(0f, 0.65f, 0f);
            item.Go.transform.localScale = new Vector3(scale, scale, 1f);
            item.Mesh.text = text;
            item.Mesh.color = color;
            item.BaseColor = color;
            item.Duration = Mathf.Max(0.25f, duration);
            item.Timer = item.Duration;
            item.Velocity = new Vector3(0f, 1.05f, 0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _floatPool.Count; i++)
            {
                var it = _floatPool[i];
                if (it.Timer <= 0f) continue;
                it.Timer -= dt;
                if (it.Timer <= 0f)
                {
                    it.Go.SetActive(false);
                    continue;
                }
                it.Go.transform.position += it.Velocity * dt;
                float alpha = Mathf.Clamp01(it.Timer / it.Duration);
                Color c = it.BaseColor;
                c.a = alpha;
                it.Mesh.color = c;
            }
        }
    }
}
