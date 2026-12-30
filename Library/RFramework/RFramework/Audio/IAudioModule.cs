using System;
using System.Threading;
using System.Threading.Tasks;

namespace RFramework
{
    /// <summary>
    /// 音频模块接口。提供 BGM/SFX/UI 三组内置音轨，
    /// 音量独立控制，BGM 淡入淡出，SFX AudioSource 池并发播放。
    /// </summary>
    public interface IAudioModule
    {
        /// <summary>
        /// BGM 分类音量，限制到 0~1，拒绝 NaN；立即作用于当前 BGM，并保留播放倍率及静音状态。
        /// </summary>
        float BgmVolume { get; set; }

        /// <summary>
        /// SFX 音量（0~1）。
        /// </summary>
        float SfxVolume { get; set; }

        /// <summary>
        /// UI 音效音量（0~1）。
        /// </summary>
        float UIVolume { get; set; }

        /// <summary>
        /// 全局静音。
        /// </summary>
        bool Muted { get; set; }

        /// <summary>
        /// 获取已缓存音频资源数量。
        /// </summary>
        int LoadedAudioAssetCount { get; }

        /// <summary>
        /// 获取当前 BGM 资源路径；未播放时返回 null。
        /// </summary>
        string CurrentBgmAssetName { get; }

        /// <summary>
        /// 获取当前 BGM 是否处于暂停状态。
        /// </summary>
        bool IsBgmPaused { get; }

        /// <summary>
        /// 设置依赖模块引用。
        /// </summary>
        /// <param name="resourceModule">资源模块，用于加载音频资源。</param>
        /// <param name="eventModule">事件模块（兼容旧调用，无需传入）。</param>
        /// <param name="poolModule">对象池模块（兼容旧调用，无需传入）。</param>
        void SetDependencies(IResourceModule resourceModule, IEventModule eventModule = null, IPoolModule poolModule = null);

        /// <summary>
        /// 设置音频辅助器。
        /// </summary>
        /// <param name="helper">音频辅助器实例。</param>
        void SetHelper(IAudioHelper helper);

        /// <summary>
        /// 播放 BGM。返回句柄，可通过句柄停止或取消回调。
        /// </summary>
        /// <param name="assetName">音频资源路径。</param>
        /// <param name="volume">音量倍率（0~1）。</param>
        /// <param name="loop">是否循环。</param>
        /// <param name="fadeInSeconds">淡入时长（秒），0 为立即。</param>
        /// <param name="completeDelaySeconds">播放完毕后延迟多少秒再触发回调。</param>
        /// <param name="onComplete">播放完毕 + 延迟后的回调。Stop 后不会被触发。</param>
        AudioHandle PlayBgm(string assetName, float volume = 1f, bool loop = true,
            float fadeInSeconds = 0f, float completeDelaySeconds = 0f, Action onComplete = null);

        /// <summary>
        /// 异步加载并播放 BGM。用于 StreamingAssets、persistentDataPath 等不能同步解码的音频文件。
        /// </summary>
        /// <param name="assetName">音频资源路径，文件资源需保留扩展名。</param>
        /// <param name="volume">音量倍率（0~1）。</param>
        /// <param name="loop">是否循环。</param>
        /// <param name="fadeInSeconds">淡入时长（秒），0 为立即。</param>
        /// <param name="completeDelaySeconds">播放完毕后延迟多少秒再触发回调。</param>
        /// <param name="onComplete">播放完毕与延迟后的回调。</param>
        /// <param name="ct">取消令牌。</param>
        /// <returns>播放句柄。</returns>
        Task<AudioHandle> PlayBgmAsync(string assetName, float volume = 1f, bool loop = true,
            float fadeInSeconds = 0f, float completeDelaySeconds = 0f,
            Action onComplete = null, CancellationToken ct = default);

        /// <summary>
        /// 停止 BGM。
        /// </summary>
        /// <param name="fadeOutSeconds">淡出时长（秒），0 为立即。</param>
        void StopBgm(float fadeOutSeconds = 0f);

        /// <summary>
        /// 暂停 BGM。
        /// </summary>
        void PauseBgm();

        /// <summary>
        /// 恢复 BGM。
        /// </summary>
        void ResumeBgm();

        /// <summary>
        /// 播放 SFX。返回句柄，可通过句柄单独停止或取消回调。
        /// </summary>
        /// <param name="assetName">音频资源路径。</param>
        /// <param name="volume">音量倍率（0~1）。</param>
        /// <param name="completeDelaySeconds">播放完毕后延迟多少秒再触发回调。</param>
        /// <param name="onComplete">播放完毕 + 延迟后的回调。Stop 后不会被触发。</param>
        AudioHandle PlaySfx(string assetName, float volume = 1f,
            float completeDelaySeconds = 0f, Action onComplete = null);

        /// <summary>
        /// 异步加载并播放 SFX。用于 StreamingAssets、persistentDataPath 等文件音频。
        /// </summary>
        /// <param name="assetName">音频资源路径，文件资源需保留扩展名。</param>
        /// <param name="volume">音量倍率（0~1）。</param>
        /// <param name="completeDelaySeconds">播放完毕后的回调延迟。</param>
        /// <param name="onComplete">播放完成回调。</param>
        /// <param name="ct">取消令牌。</param>
        /// <returns>播放句柄。</returns>
        Task<AudioHandle> PlaySfxAsync(string assetName, float volume = 1f,
            float completeDelaySeconds = 0f, Action onComplete = null,
            CancellationToken ct = default);

        /// <summary>
        /// 停止所有 SFX（同时取消所有 SFX 的回调）。
        /// </summary>
        void StopAllSfx();

        /// <summary>
        /// 播放 UI 音效。
        /// </summary>
        /// <param name="assetName">音频资源路径。</param>
        /// <param name="volume">音量倍率（0~1）。</param>
        void PlayUI(string assetName, float volume = 1f);

        /// <summary>
        /// 异步加载并播放 UI 音效。用于 StreamingAssets、persistentDataPath 等文件音频。
        /// </summary>
        /// <param name="assetName">音频资源路径，文件资源需保留扩展名。</param>
        /// <param name="volume">音量倍率（0~1）。</param>
        /// <param name="ct">取消令牌。</param>
        Task PlayUIAsync(string assetName, float volume = 1f,
            CancellationToken ct = default);

        /// <summary>
        /// 停止所有音频。
        /// </summary>
        void StopAll();

        /// <summary>
        /// 停止所有音频并清空已加载音频缓存。
        /// persistentDataPath 中的同名文件更新后调用，下一次播放会重新加载新文件。
        /// </summary>
        void ClearCache();
    }
}
