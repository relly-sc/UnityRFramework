using System;

namespace RFramework
{
    /// <summary>可选的实时播放控制。旧的自定义 IAudioHelper 可继续按播放时的音量工作。</summary>
    public interface IAudioPlaybackControl
    {
        /// <summary>音乐自然结束时立即通知，与业务回调的延时无关。暂停和主动停止时不触发。</summary>
        event Action BgmEnded;

        /// <summary>切换音效和 UI 音源静音，不改变单次播放的音量。</summary>
        /// <param name="muted">是否静音。</param>
        void SetEffectsMuted(bool muted);

        /// <summary>停止当前 UI 音效。</summary>
        void StopUI();
    }
}
