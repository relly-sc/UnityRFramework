using System;
using System.Threading;
using System.Threading.Tasks;
using RFramework;
using UnityEngine;
using UnityRFramework.Expansion;
using UnityRFramework.Runtime;

namespace UnityRFramework.Expansion
{
    /// <summary>
    /// 在 ExpansionDemo 资源更新完成后加载 HybridCLR 代码热更新入口。
    /// </summary>
    public sealed class ExpansionHybridCLRDemoGameEntry : ExpansionDemoGameEntry
    {
        private static readonly string[] StartupTags = { "preload", "hotupdate" };

        [SerializeField]
        [Tooltip("HybridCLR 清单地址。加载时按当前构建目标替换 HotUpdate/ 后的平台段，留空使用默认地址。")]
        private string manifestLocation = string.Empty;

        private readonly HybridCLRAssemblyLoader loader =
            new HybridCLRAssemblyLoader();

        /// <summary>
        /// 将代码清单、热更新程序集和 AOT 元数据纳入启动下载检查。
        /// </summary>
        protected override string[] GetStartupResourceTags()
        {
            return StartupTags;
        }

        /// <summary>
        /// 资源就绪后加载并启动热更新入口。
        /// </summary>
        protected override async Task OnResourcesReadyAsync(CancellationToken ct)
        {
            string runtimeManifestLocation = ResolveManifestLocation(manifestLocation);
            HybridCLRHotUpdateContext context = new HybridCLRHotUpdateContext(
                GameEntry.Resource,
                ContinueToDemoAsync);
            await loader.LoadAndStartAsync(
                GameEntry.Resource,
                runtimeManifestLocation,
                context,
                ct);
        }

        private static string ResolveManifestLocation(string location)
        {
            string runtimeTarget = GetRuntimeTargetName();
            const string marker = "HotUpdate/";
            int markerIndex = location?.IndexOf(marker, StringComparison.Ordinal) ?? -1;
            if (markerIndex >= 0)
            {
                int targetStart = markerIndex + marker.Length;
                int targetEnd = location.IndexOf('/', targetStart);
                if (targetEnd >= 0 && targetEnd < location.Length - 1)
                {
                    return location.Substring(0, targetStart)
                        + runtimeTarget
                        + location.Substring(targetEnd);
                }
            }

            return $"HotUpdate/{runtimeTarget}/Manifest";
        }

        private static string GetRuntimeTargetName()
        {
#if UNITY_EDITOR
            // 与 HybridCLRAssemblyLoader 校验清单时一致，不能用编辑器宿主平台推断构建目标。
            return UnityEditor.EditorUserBuildSettings.activeBuildTarget.ToString();
#else
            switch (Application.platform)
            {
                case RuntimePlatform.Android:
                    return "Android";
                case RuntimePlatform.IPhonePlayer:
                    return "iOS";
                case RuntimePlatform.WebGLPlayer:
                    return "WebGL";
                case RuntimePlatform.WindowsPlayer:
                    return Environment.Is64BitProcess ? "StandaloneWindows64" : "StandaloneWindows";
                case RuntimePlatform.LinuxPlayer:
                    return "StandaloneLinux64";
                case RuntimePlatform.OSXPlayer:
                    return "StandaloneOSX";
                default:
                    throw new RFrameworkException(
                        $"Unsupported HybridCLR runtime platform '{Application.platform}'.");
            }
#endif
        }

        /// <summary>
        /// 由热更新入口确认后继续进入现有 AOT Demo。
        /// </summary>
        private Task ContinueToDemoAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            StartDemo();
            return Task.CompletedTask;
        }

        /// <summary>
        /// 场景或框架退出时先停止热更新入口，再清理基础启动流程。
        /// </summary>
        protected override void OnDestroy()
        {
            try
            {
                loader.Shutdown();
            }
            catch (Exception exception)
            {
                if (RFrameworkLog.IsInitialized)
                {
                    Log.Error(
                        "[ExpansionHybridCLRDemo] Hot update shutdown failed: {0}",
                        exception);
                }
            }
            finally
            {
                base.OnDestroy();
            }
        }
    }
}
