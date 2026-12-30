using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.Video;

namespace UnityRFramework.Expansion
{
    /// <summary>由 Unity 视频播放器解码的 UGUI 面板，支持视频剪辑或 URL，面板停用时释放播放。</summary>
    [RequireComponent(typeof(VideoPlayer)), DisallowMultipleComponent]
    public sealed class VideoPlayerPanel : MonoBehaviour
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private RawImage display;
        [SerializeField] private AspectRatioFitter aspect;
        [SerializeField] private Text status;
        [SerializeField] private Text clock;
        [SerializeField] private Button play;
        [SerializeField] private Button fullscreen;
        [SerializeField] private Slider progress;
        [SerializeField] private Slider volume;
        [SerializeField] private bool playOnEnable;
        [SerializeField] private UnityEvent<string> onError = new UnityEvent<string>();

        private VideoPlayer player;
        private bool loading;
        private int lastSecond = -1;
        private int originalIndex;
        private Vector3 originalScale;

        /// <summary>当前视图是否铺满根画布。</summary>
        public bool IsFullscreen { get; private set; }

        /// <summary>视频地址无效或解码失败时的错误通知。</summary>
        public UnityEvent<string> OnError => onError;

        private void OnEnable()
        {
            player = GetComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            player.prepareCompleted += Prepared;
            player.errorReceived += Failed;
            player.loopPointReached += Ended;
            if (play) play.onClick.AddListener(TogglePlayback);
            if (fullscreen) fullscreen.onClick.AddListener(ToggleFullscreen);
            if (progress) progress.onValueChanged.AddListener(Seek);
            if (volume) volume.onValueChanged.AddListener(SetVolume);
            ResetControls();
            if (playOnEnable) Play();
        }

        private void OnDisable()
        {
            if (play) play.onClick.RemoveListener(TogglePlayback);
            if (fullscreen) fullscreen.onClick.RemoveListener(ToggleFullscreen);
            if (progress) progress.onValueChanged.RemoveListener(Seek);
            if (volume) volume.onValueChanged.RemoveListener(SetVolume);
            if (IsFullscreen && panel) ToggleFullscreen();
            if (!player) return;
            player.prepareCompleted -= Prepared;
            player.errorReceived -= Failed;
            player.loopPointReached -= Ended;
            Stop();
        }

        /// <summary>切换到本地路径或远程 URL 并开始准备。</summary>
        public void OpenUrl(string url)
        {
            Stop();
            if (string.IsNullOrWhiteSpace(url))
            {
                Failed(player, "视频地址为空");
                return;
            }
            player.source = VideoSource.Url;
            player.url = url;
            Play();
        }

        /// <summary>切换到项目中的视频剪辑。</summary>
        public void OpenClip(VideoClip clip)
        {
            Stop();
            player.source = VideoSource.VideoClip;
            player.clip = clip;
            Play();
        }

        /// <summary>首次播放先准备资源，暂停后继续播放。</summary>
        public void Play()
        {
            if (loading || !isActiveAndEnabled) return;
            if (player.source == VideoSource.Url ? string.IsNullOrWhiteSpace(player.url) : !player.clip)
            {
                Failed(player, "未指定视频");
                return;
            }
            if (player.isPrepared) Prepared(player);
            else
            {
                loading = true;
                if (status) status.text = "正在加载…";
                SetCaption(play, "取消");
                player.Prepare();
            }
        }

        /// <summary>暂停并保留当前位置。</summary>
        public void Pause()
        {
            if (!player.isPrepared) return;
            player.Pause();
            SetCaption(play, "播放");
        }

        /// <summary>停止播放或取消准备，清空画面和进度。</summary>
        public void Stop()
        {
            loading = false;
            if (player) player.Stop();
            ResetControls();
        }

        private void TogglePlayback()
        {
            if (loading) Stop();
            else if (player.isPlaying) Pause();
            else Play();
        }

        private void Prepared(VideoPlayer source)
        {
            if (!source.isPrepared || !isActiveAndEnabled) return;
            loading = false;
            if (status) status.text = "";
            if (aspect && source.height > 0) aspect.aspectRatio = (float)source.width / source.height;
            if (volume)
            {
                volume.interactable = source.audioTrackCount > 0 && source.canSetDirectAudioVolume;
                SetVolume(volume.value);
            }
            if (progress) progress.interactable = source.canSetTime && HasDuration();
            source.Play();
            SetCaption(play, "暂停");
        }

        private void Failed(VideoPlayer source, string message)
        {
            Stop();
            if (status) status.text = message;
            onError.Invoke(message);
        }

        private void Ended(VideoPlayer source)
        {
            if (source.isLooping) return;
            SetCaption(play, "播放");
        }

        private void ResetControls()
        {
            if (display)
            {
                display.enabled = false;
                display.texture = null;
            }
            if (status) status.text = "";
            if (clock) clock.text = "00:00 / 00:00";
            lastSecond = -1;
            if (volume) volume.interactable = false;
            if (progress)
            {
                progress.interactable = false;
                progress.SetValueWithoutNotify(0);
            }
            SetCaption(play, "播放");
        }

        private void Update()
        {
            if (!player.isPrepared) return;
            if (display && player.texture && display.texture != player.texture)
            {
                display.texture = player.texture;
                display.enabled = true;
            }
            if (!HasDuration() || player.time < 0) return;
            if (progress) progress.SetValueWithoutNotify((float)(player.time / player.length));
            int current = (int)player.time;
            if (clock && current != lastSecond)
            {
                int total = (int)player.length;
                clock.text = $"{current / 60:00}:{current % 60:00} / {total / 60:00}:{total % 60:00}";
                lastSecond = current;
            }
        }

        private bool HasDuration() => player.length > 0 && !double.IsInfinity(player.length);

        /// <summary>按归一化进度定位；不支持跳转的流忽略请求。</summary>
        public void Seek(float position)
        {
            if (player.isPrepared && player.canSetTime && HasDuration())
                player.time = Mathf.Clamp01(position) * player.length;
        }

        /// <summary>调整第一条直接输出音轨的音量。</summary>
        public void SetVolume(float value)
        {
            if (player.isPrepared && player.audioTrackCount > 0 && player.canSetDirectAudioVolume)
                player.SetDirectAudioVolume(0, Mathf.Clamp01(value));
        }

        /// <summary>仅将展示层铺满根 Canvas，不改变系统分辨率或宿主对象的生命周期。</summary>
        public void ToggleFullscreen()
        {
            if (!panel) return;
            if (!IsFullscreen)
            {
                var canvas = GetComponentInParent<Canvas>();
                if (!canvas) return;
                originalIndex = panel.GetSiblingIndex();
                originalScale = panel.localScale;
                panel.SetParent(canvas.rootCanvas.transform, false);
                panel.SetAsLastSibling();
                panel.localScale = Vector3.one;
            }
            else
            {
                panel.SetParent(transform, false);
                panel.SetSiblingIndex(originalIndex);
                panel.localScale = originalScale;
            }
            IsFullscreen = !IsFullscreen;
            SetCaption(fullscreen, IsFullscreen ? "还原" : "全屏");
        }

        private static void SetCaption(Button button, string value)
        {
            if (button && button.GetComponentInChildren<Text>() is Text label) label.text = value;
        }
    }
}
