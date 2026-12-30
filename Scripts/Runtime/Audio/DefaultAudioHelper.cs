using System;
using System.Collections;
using System.Collections.Generic;
using RFramework;
using UnityEngine;

namespace UnityRFramework.Runtime
{
    /// <summary>
    /// 默认音频辅助器。自建 BGM/SFX 池/UI 三组 AudioSource，
    /// 实现淡入淡出和完成回调协程。通过 Resource 模块同步加载 AudioClip。
    /// </summary>
    [UnityEngine.Scripting.Preserve]
    public class DefaultAudioHelper : AudioHelperBase, IAudioPlaybackControl
    {
        /// <summary>
        /// BGM 专属 AudioSource（单实例）。
        /// </summary>
        private AudioSource bgmSource;

        /// <summary>
        /// SFX AudioSource 池（并发播放，最多 16 个）。
        /// </summary>
        private readonly List<AudioSource> sfxPool = new List<AudioSource>();

        /// <summary>
        /// UI 音效专属 AudioSource（单实例）。
        /// </summary>
        private AudioSource uiSource;

        /// <summary>
        /// BGM 淡入淡出协程引用。
        /// </summary>
        private Coroutine bgmFadeCoroutine;

        // 音量设置与淡入淡出分开，避免协程用播放时的旧音量覆盖实时设置。
        private float bgmVolume = 1f;
        private float bgmFadeMultiplier = 1f;

        /// <summary>
        /// BGM 完成回调协程引用。
        /// </summary>
        private Coroutine bgmCompleteCoroutine;

        private const int SfxPoolMaxSize = 16;
        private readonly int[] sfxOwners = new int[SfxPoolMaxSize];
        private readonly Dictionary<int, Coroutine> callbacks = new Dictionary<int, Coroutine>();
        private bool bgmPaused;

        /// <inheritdoc/>
        public event Action BgmEnded;

        /// <inheritdoc/>
        public void SetEffectsMuted(bool muted)
        {
            foreach (AudioSource source in sfxPool) source.mute = muted;
            uiSource.mute = muted;
        }

        /// <inheritdoc/>
        public void StopUI()
        {
            uiSource.Stop();
            uiSource.clip = null;
        }

        /// <summary>
        /// 创建 BGM 与 UI 音源，音效池按需扩容。
        /// </summary>
        private void Awake()
        {
            CreateAudioSources();
        }

        /// <summary>
        /// 创建 AudioSource 子物体和组件。
        /// </summary>
        private void CreateAudioSources()
        {
            GameObject bgmGo = new GameObject("BGM");
            bgmGo.transform.SetParent(transform);
            bgmSource = bgmGo.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;

            GameObject uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform);
            uiSource = uiGo.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
        }

        // ====== BGM ======

        /// <inheritdoc cref="IAudioHelper.PlayBgm"/>
        public override void PlayBgm(object audioAsset, float volume, bool loop,
            float fadeInSeconds, float completeDelaySeconds, Action onComplete)
        {
            AudioClip clip = audioAsset as AudioClip;
            if (clip == null)
            {
                return;
            }

            StopBgmCoroutines();

            bgmSource.clip = clip;
            bgmSource.loop = loop;
            bgmVolume = volume;
            bgmFadeMultiplier = 0f;
            bgmSource.volume = 0f;
            bgmSource.Play();

            StartBgmFade(fadeInSeconds);

            bgmPaused = false;
            if (!loop || onComplete != null)
            {
                bgmCompleteCoroutine = StartCoroutine(BgmCompleteRoutine(completeDelaySeconds, onComplete));
            }
        }

        /// <inheritdoc cref="IAudioHelper.StopBgm"/>
        public override void StopBgm(float fadeOutSeconds)
        {
            StopBgmCoroutines();

            if (fadeOutSeconds > 0f && bgmSource.isPlaying)
            {
                bgmFadeCoroutine = StartCoroutine(FadeOutAndStopRoutine(fadeOutSeconds));
            }
            else
            {
                bgmSource.Stop();
                bgmSource.clip = null;
            }
        }

        /// <inheritdoc cref="IAudioHelper.PauseBgm"/>
        public override void PauseBgm()
        {
            bgmPaused = true;
            bgmSource.Pause();
        }

        /// <inheritdoc cref="IAudioHelper.ResumeBgm"/>
        public override void ResumeBgm()
        {
            bgmPaused = false;
            bgmSource.UnPause();
        }

        /// <inheritdoc cref="IAudioHelper.SetBgmVolume"/>
        public override void SetBgmVolume(float volume)
        {
            bgmVolume = volume;
            ApplyBgmVolume();
        }

        // ====== SFX ======

        /// <inheritdoc cref="IAudioHelper.PlaySfx"/>
        public override void PlaySfx(int handleId, object audioAsset, float volume,
            float completeDelaySeconds, Action onComplete)
        {
            AudioClip clip = audioAsset as AudioClip;
            if (clip == null)
            {
                return;
            }

            int index = sfxPool.FindIndex(source => !source.isPlaying);
            if (index < 0 && sfxPool.Count < SfxPoolMaxSize)
            {
                index = sfxPool.Count;
                var child = new GameObject($"SFX_{index}");
                child.transform.SetParent(transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.mute = uiSource.mute;
                sfxPool.Add(source);
            }
            else if (index < 0)
            {
                // 抢占正在播放的音源时，必须同时取消原播放的回调。
                index = 0;
                StopSfx(sfxOwners[index]);
            }

            AudioSource sfx = sfxPool[index];
            sfxOwners[index] = handleId;
            sfx.clip = clip;
            sfx.volume = volume;
            sfx.loop = false;
            sfx.Play();
            if (onComplete != null)
            {
                callbacks[handleId] = StartCoroutine(
                    SfxCompleteRoutine(handleId, index, completeDelaySeconds, onComplete));
            }
        }

        /// <inheritdoc/>
        public override void StopSfx(int handleId)
        {
            if (callbacks.TryGetValue(handleId, out Coroutine pending))
            {
                StopCoroutine(pending);
                callbacks.Remove(handleId);
            }

            int index = Array.IndexOf(sfxOwners, handleId);
            if (index < 0 || handleId == 0) return;
            sfxPool[index].Stop();
            sfxPool[index].clip = null;
            sfxOwners[index] = 0;
        }

        /// <inheritdoc/>
        public override void StopAllSfx()
        {
            foreach (Coroutine pending in callbacks.Values) StopCoroutine(pending);
            callbacks.Clear();
            foreach (AudioSource source in sfxPool)
            {
                source.Stop();
                source.clip = null;
            }
            Array.Clear(sfxOwners, 0, sfxOwners.Length);
        }

        private void Update()
        {
            for (int i = 0; i < sfxPool.Count; i++)
            {
                if (sfxOwners[i] == 0 || sfxPool[i].isPlaying) continue;
                sfxOwners[i] = 0;
                sfxPool[i].clip = null;
            }
        }

        // ====== UI ======

        /// <inheritdoc cref="IAudioHelper.PlayUI"/>
        public override void PlayUI(object audioAsset, float volume)
        {
            AudioClip clip = audioAsset as AudioClip;
            if (clip == null)
            {
                return;
            }

            uiSource.clip = clip;
            uiSource.volume = volume;
            uiSource.loop = false;
            uiSource.Play();
        }

        // ====== 内部方法 ======

        /// <summary>
        /// 取消 BGM 的淡入淡出和完成回调协程。
        /// </summary>
        private void StopBgmCoroutines()
        {
            if (bgmFadeCoroutine != null)
            {
                StopCoroutine(bgmFadeCoroutine);
                bgmFadeCoroutine = null;
            }

            if (bgmCompleteCoroutine != null)
            {
                StopCoroutine(bgmCompleteCoroutine);
                bgmCompleteCoroutine = null;
            }
        }

        /// <summary>
        /// 启动 BGM 淡入协程。
        /// </summary>
        /// <param name="duration">过渡时长。</param>
        private void StartBgmFade(float duration)
        {
            if (duration <= 0f)
            {
                bgmFadeMultiplier = 1f;
                ApplyBgmVolume();
                return;
            }

            bgmFadeCoroutine = StartCoroutine(FadeRoutine(duration));
        }

        private void ApplyBgmVolume()
        {
            bgmSource.volume = bgmVolume * bgmFadeMultiplier;
        }

        /// <summary>
        /// BGM 淡入协程：只更新淡入倍率，始终使用最新目标音量。
        /// </summary>
        /// <param name="duration">过渡时长。</param>
        private IEnumerator FadeRoutine(float duration)
        {
            float start = bgmFadeMultiplier;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                bgmFadeMultiplier = Mathf.Lerp(start, 1f, elapsed / duration);
                ApplyBgmVolume();
                yield return null;
            }

            bgmFadeMultiplier = 1f;
            ApplyBgmVolume();
            bgmFadeCoroutine = null;
        }

        /// <summary>
        /// BGM 淡出后停止协程：淡出 → 停止 AudioSource → 清空 clip。
        /// </summary>
        /// <param name="fadeOut">淡出时长。</param>
        private IEnumerator FadeOutAndStopRoutine(float fadeOut)
        {
            float start = bgmFadeMultiplier;
            float elapsed = 0f;

            while (elapsed < fadeOut)
            {
                elapsed += Time.deltaTime;
                bgmFadeMultiplier = Mathf.Lerp(start, 0f, elapsed / fadeOut);
                ApplyBgmVolume();
                yield return null;
            }

            bgmFadeMultiplier = 0f;
            ApplyBgmVolume();
            bgmSource.Stop();
            bgmSource.clip = null;
            bgmFadeCoroutine = null;
        }

        /// <summary>
        /// BGM 完成回调协程：等播完 → 延迟 → 执行回调。
        /// </summary>
        /// <param name="delaySeconds">延迟秒数。</param>
        /// <param name="callback">回调委托。</param>
        private IEnumerator BgmCompleteRoutine(float delaySeconds, Action callback)
        {
            yield return null;
            while (bgmPaused || bgmSource.isPlaying) yield return null;

            bgmSource.clip = null;
            BgmEnded?.Invoke();
            if (callback != null && delaySeconds > 0f) yield return new WaitForSeconds(delaySeconds);
            bgmCompleteCoroutine = null;
            callback?.Invoke();
        }

        private IEnumerator SfxCompleteRoutine(int handleId, int index, float delaySeconds, Action callback)
        {
            // 自然结束的音效允许延迟回调，但不能再拥有被下一段音效复用的音源。
            yield return null;
            while (sfxOwners[index] == handleId && sfxPool[index].isPlaying) yield return null;
            if (delaySeconds > 0f) yield return new WaitForSeconds(delaySeconds);
            callbacks.Remove(handleId);
            callback.Invoke();
        }
    }
}
