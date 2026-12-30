using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace RFramework
{
    /// <summary>
    /// 资源模块核心实现。
    /// 负责引用计数管理、并发加载去重、延迟释放调度。
    /// 所有引擎特定资源操作委托给 IResourceHelper，保持 Library 层纯 C#。
    /// </summary>
    internal sealed class ResourceModule : RFrameworkModule, IResourceModule
    {
        /// <summary>
        /// 获取框架模块优先级。
        /// 资源是配置、场景、实体、UI、音频和本地化的共同依赖。
        /// 高优先级使其先于消费者更新，并在关闭时最后释放。
        /// </summary>
        internal override int Order
        {
            get { return 50; }
        }

        // ==================== 依赖注入 ====================

        /// <summary>资源辅助器，封装所有引擎特定资源操作</summary>
        private IResourceHelper helper;

        /// <summary>事件模块引用，用于分发加载失败事件。惰性获取，可能为 null（事件模块未就绪时）。</summary>
        private IEventModule eventModule;

        // ==================== 配置 ====================

        /// <summary>资源运行模式</summary>
        private ResourcePlayMode playMode = ResourcePlayMode.EditorSimulate;

        /// <summary>默认 CDN 地址（Host 模式使用）</summary>
        private string defaultHostServer;

        /// <summary>备用 CDN 地址</summary>
        private string fallbackHostServer;

        /// <summary>资源包裹名称</summary>
        private string packageName = "DefaultPackage";

        /// <summary>是否已完成初始化</summary>
        private bool isInitialized;

        /// <summary>当前初始化任务。并发调用共享同一初始化流程。</summary>
        private Task initializationTask;

        /// <summary>是否已进入关闭流程。置位后新加载请求直接失败，在飞加载续体不再写回缓存。</summary>
        private bool isShutdown;

        // ==================== 资源缓存（引用计数） ====================

        /// <summary>
        /// 资源缓存键：规范化路径 + 资源类型。
        /// 同一路径以不同泛型类型加载时视为不同资源（避免类型不匹配却返回 null 且引用计数仍 +1）；
        /// 仅由明确支持别名的辅助器合并地址。
        /// </summary>
        private readonly struct AssetCacheKey : IEquatable<AssetCacheKey>
        {
            /// <summary>辅助器定义的缓存地址。</summary>
            public readonly string Location;

            /// <summary>资源类型。</summary>
            public readonly Type AssetType;

            public AssetCacheKey(string location, Type assetType)
            {
                Location = location;
                AssetType = assetType;
            }

            public bool Equals(AssetCacheKey other)
            {
                return string.Equals(Location, other.Location) && AssetType == other.AssetType;
            }

            public override bool Equals(object obj)
            {
                return obj is AssetCacheKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((Location != null ? Location.GetHashCode() : 0) * 397) ^
                           (AssetType != null ? AssetType.GetHashCode() : 0);
                }
            }
        }

        /// <summary>已加载资源缓存：AssetCacheKey → CachedAsset</summary>
        private readonly Dictionary<AssetCacheKey, CachedAsset> loadedAssets =
            new Dictionary<AssetCacheKey, CachedAsset>();

        private sealed class PendingLoad
        {
            public readonly List<TaskCompletionSource<CachedAsset>> Waiters = new List<TaskCompletionSource<CachedAsset>>();
            public readonly CancellationTokenSource Cancellation = new CancellationTokenSource();
            // 最后一个等待者取消后才创建，同地址重试须等旧句柄清理完毕。
            public TaskCompletionSource<bool> Drained;
        }

        private readonly Dictionary<AssetCacheKey, PendingLoad> pendingLoads =
            new Dictionary<AssetCacheKey, PendingLoad>();

        /// <summary>保护 loadedAssets / pendingLoads 跨线程访问的锁（底层加载续体可能在线程池线程上执行）。</summary>
        private readonly object loadLock = new object();


        /// <summary>已加载的场景 location 集合</summary>
        private readonly HashSet<string> loadedScenes = new HashSet<string>();

        /// <summary>待回收资源队列（UnloadAsset 后引用计数为 0 的资源）</summary>
        private readonly Queue<CachedAsset> releaseQueue = new Queue<CachedAsset>();

        // ==================== 内部类型 ====================

        /// <summary>
        /// 已加载资源的内部缓存对象。追踪引用计数，但不持有底层句柄（句柄由 IResourceHelper 管理）。
        /// </summary>
        private sealed class CachedAsset
        {
            /// <summary>资源路径</summary>
            public string Location;

            /// <summary>加载的资源对象</summary>
            public object Asset;

            /// <summary>资源类型</summary>
            public Type AssetType;

            /// <summary>引用计数</summary>
            public int RefCount;
            public bool Queued;
            public AssetCacheKey Key;

            /// <summary>是否可以被释放（引用计数为 0）</summary>
            public bool CanRelease
            {
                get { return RefCount <= 0; }
            }
        }

        // ==================== 配置方法 ====================

        /// <summary>
        /// 设置资源辅助器（必须在 InitializeAsync 之前调用）。
        /// </summary>
        /// <param name="helper">资源辅助器实例，由 Runtime 层创建并注入。</param>
        public void SetHelper(IResourceHelper helper)
        {
            if (isInitialized)
            {
                throw new InvalidOperationException("ResourceModule: Cannot change helper after initialization.");
            }

            this.helper = helper ?? throw new RFrameworkException("Resource helper is invalid.");
        }

        /// <summary>
        /// 设置资源运行模式（必须在 InitializeAsync 之前调用）。
        /// </summary>
        /// <param name="playMode">资源运行模式。</param>
        public void SetPlayMode(ResourcePlayMode playMode)
        {
            if (isInitialized)
            {
                throw new InvalidOperationException("ResourceModule: Cannot change play mode after initialization.");
            }

            this.playMode = playMode;
        }

        /// <summary>
        /// 设置远程资源服务器地址（Host 模式必须）。
        /// </summary>
        /// <param name="defaultHostServer">默认 CDN 地址。</param>
        /// <param name="fallbackHostServer">备用 CDN 地址。</param>
        public void SetRemoteServiceUrl(string defaultHostServer, string fallbackHostServer)
        {
            if (isInitialized)
            {
                throw new InvalidOperationException(
                    "ResourceModule: Cannot change remote service URL after initialization.");
            }

            this.defaultHostServer = defaultHostServer;
            this.fallbackHostServer = fallbackHostServer;
        }

        /// <summary>
        /// 设置资源包裹名称（必须在 InitializeAsync 之前调用，默认 "DefaultPackage"）。
        /// </summary>
        /// <param name="packageName">资源包裹名称。</param>
        public void SetPackageName(string packageName)
        {
            if (isInitialized)
            {
                throw new InvalidOperationException(
                    "ResourceModule: Cannot change package name after initialization.");
            }

            this.packageName = packageName ?? "DefaultPackage";
        }

        // ==================== 初始化 ====================

        /// <summary>
        /// 初始化资源系统。调用前必须先设置 PlayMode、RemoteServiceUrl 和 Helper。
        /// 异步等待资源系统初始化、资源包裹创建及文件系统挂载完成。
        /// </summary>
        public Task InitializeAsync()
        {
            if (isInitialized)
            {
                return Task.CompletedTask;
            }

            if (initializationTask != null && !initializationTask.IsCompleted)
            {
                return initializationTask;
            }

            initializationTask = InitializeInternalAsync();
            return initializationTask;
        }

        private async Task InitializeInternalAsync()
        {
            try
            {
                if (isShutdown)
                {
                    throw new ObjectDisposedException(nameof(ResourceModule));
                }

                EnsureHelper();
                await helper.InitializeAsync(packageName, playMode, defaultHostServer, fallbackHostServer);

                if (isShutdown)
                {
                    throw new ObjectDisposedException(nameof(ResourceModule));
                }

                isInitialized = true;
            }
            finally
            {
                if (!isInitialized)
                {
                    initializationTask = null;
                }
            }
        }

        // ==================== 资源加载 ====================

        /// <summary>
        /// 异步加载资源。同一资源并发请求自动去重（第二个请求等待第一个完成）。
        /// 返回的资源通过引用计数管理——每调用一次 LoadAssetAsync 计数 +1。
        /// </summary>
        /// <typeparam name="T">资源类型。</typeparam>
        /// <param name="location">资源路径。</param>
        /// <param name="priority">加载优先级（越大越优先）。</param>
        /// <param name="ct">取消令牌。</param>
        /// <param name="onProgress">加载进度回调（0~1），可为 null。</param>
        /// <returns>加载的资源对象。</returns>
        public async Task<T> LoadAssetAsync<T>(string location, uint priority = 0,
            CancellationToken ct = default, IProgress<float> onProgress = null) where T : class
        {
            EnsureInitialized();

            if (string.IsNullOrEmpty(location))
            {
                throw new ArgumentNullException(nameof(location));
            }

            // 调用方令牌已取消或模块已关闭：直接抛出取消，不再发起加载
            if (ct.IsCancellationRequested || isShutdown)
            {
                throw new OperationCanceledException(ct.IsCancellationRequested ? ct : CancellationToken.None);
            }

            AssetCacheKey key = new AssetCacheKey(NormalizeLocation(location), typeof(T));
            PendingLoad batch = null;
            Task previousCleanup = null;
            TaskCompletionSource<CachedAsset> waiter = null;
            CachedAsset cached;
            bool start = false;
            lock (loadLock)
            {
                if (loadedAssets.TryGetValue(key, out cached))
                {
                    cached.RefCount++;
                }
                else
                {
                    if (!pendingLoads.TryGetValue(key, out batch) || batch.Drained != null)
                    {
                        previousCleanup = batch?.Drained?.Task;
                        batch = new PendingLoad();
                        pendingLoads[key] = batch;
                        start = true;
                    }

                    waiter = new TaskCompletionSource<CachedAsset>(TaskCreationOptions.RunContinuationsAsynchronously);
                    batch.Waiters.Add(waiter);
                }
            }

            if (waiter != null)
            {
                using (ct.Register(() => CancelWaiter(batch, waiter)))
                {
                    if (start)
                    {
                        _ = LoadSharedAsync<T>(key, location, priority, batch, previousCleanup, onProgress);
                    }

                    cached = await waiter.Task;
                }
            }

            try
            {
                if (isShutdown) throw new OperationCanceledException();
                if (!start) onProgress?.Report(1f);
                return (T)cached.Asset;
            }
            catch
            {
                lock (loadLock) ReleaseReferenceUnsafe(cached);
                throw;
            }
        }

        private void CancelWaiter(PendingLoad batch, TaskCompletionSource<CachedAsset> waiter)
        {
            bool cancel;
            lock (loadLock)
            {
                if (!waiter.TrySetCanceled()) return;
                batch.Waiters.Remove(waiter);
                cancel = batch.Waiters.Count == 0;
                if (cancel)
                    batch.Drained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            if (cancel)
            {
                try { batch.Cancellation.Cancel(); }
                catch (ObjectDisposedException) { } // 加载可能刚好完成。
            }
        }

        private async Task LoadSharedAsync<T>(AssetCacheKey key, string location, uint priority,
            PendingLoad batch, Task previousCleanup, IProgress<float> progress) where T : class
        {
            object asset = null;
            try
            {
                if (previousCleanup != null) await previousCleanup;
                CancellationToken token = batch.Cancellation.Token;
                token.ThrowIfCancellationRequested();
                asset = await helper.LoadAssetAsync(location, typeof(T), priority, token, progress);
                token.ThrowIfCancellationRequested();
                if (!(asset is T))
                {
                    throw new RFrameworkException($"LoadAssetAsync<{typeof(T).Name}> failed or returned incompatible type: {location}");
                }

                lock (loadLock)
                {
                    if (isShutdown || batch.Waiters.Count == 0) throw new OperationCanceledException();
                    // 在唤醒调用方前一次性占用所有引用。续体只允许异步运行。
                    var result = new CachedAsset
                    {
                        Key = key, Location = location, AssetType = typeof(T), Asset = asset,
                        RefCount = batch.Waiters.Count
                    };
                    loadedAssets.Add(key, result);
                    pendingLoads.Remove(key);
                    foreach (var waiter in batch.Waiters) waiter.TrySetResult(result);
                }
            }
            catch (Exception ex)
            {
                bool cancelled = ex is OperationCanceledException || isShutdown;
                try
                {
                    if (asset != null) helper?.ReleaseAsset(location, typeof(T));
                }
                finally
                {
                    lock (loadLock)
                    {
                        if (pendingLoads.TryGetValue(key, out var current) && current == batch)
                            pendingLoads.Remove(key);
                        foreach (var waiter in batch.Waiters)
                        {
                            if (cancelled) waiter.TrySetCanceled();
                            else waiter.TrySetException(ex);
                        }
                        batch.Drained?.TrySetResult(true);
                    }
                }

                if (!cancelled) FireLoadFailedEvent<T>(location, ex.Message);
            }
            finally
            {
                batch.Cancellation.Dispose();
            }
        }

        /// <summary>
        /// 同步加载资源。由 Runtime 辅助器内部阻塞等待异步完成。
        /// 仅在确实需要同步加载时使用，不建议在热更层调用。
        /// </summary>
        /// <typeparam name="T">资源类型。</typeparam>
        /// <param name="location">资源路径。</param>
        /// <returns>加载的资源对象。</returns>
        public T LoadAssetSync<T>(string location) where T : class
        {
            EnsureInitialized();

            if (string.IsNullOrEmpty(location))
            {
                throw new ArgumentNullException(nameof(location));
            }

            string normalized = NormalizeLocation(location);
            AssetCacheKey key = new AssetCacheKey(normalized, typeof(T));

            // 检查缓存（复合键含类型，天然校验类型）
            lock (loadLock)
            {
                if (loadedAssets.TryGetValue(key, out CachedAsset cached))
                {
                    cached.RefCount++;
                    return cached.Asset as T;
                }

                if (pendingLoads.ContainsKey(key))
                {
                    throw new RFrameworkException(
                        "LoadAssetSync can not run while the same asset is loading asynchronously. Await LoadAssetAsync instead.");
                }
            }

            object asset = helper.LoadAssetSync(location, typeof(T));

            if (asset == null)
            {
                FireLoadFailedEvent<T>(location, $"LoadAssetSync<{typeof(T).Name}> failed: {location}");
                throw new RFrameworkException(
                    $"LoadAssetSync<{typeof(T).Name}> failed: {location}");
            }

            if (!(asset is T))
            {
                helper.ReleaseAsset(location, typeof(T));
                FireLoadFailedEvent<T>(location,
                    $"LoadAssetSync<{typeof(T).Name}> returned incompatible asset type: {location}");
                throw new RFrameworkException(
                    $"LoadAssetSync<{typeof(T).Name}> returned incompatible asset type " +
                    $"'{asset.GetType().Name}' for: {location}");
            }

            CachedAsset newCached = new CachedAsset
            {
                Location = location,
                Asset = asset,
                AssetType = typeof(T),
                Key = key,
                RefCount = 1
            };

            lock (loadLock)
            {
                loadedAssets[key] = newCached;
            }

            return newCached.Asset as T;
        }

        // ==================== 场景加载 ====================

        /// <summary>
        /// 异步加载场景。
        /// </summary>
        /// <param name="location">场景资源路径。</param>
        /// <param name="sceneMode">场景加载模式：0=Single 替换当前场景，1=Additive 叠加到当前场景（与 UnityEngine.SceneManagement.LoadSceneMode 值一致）。</param>
        /// <param name="activateOnLoad">是否加载完成后立即激活。</param>
        /// <param name="priority">加载优先级。</param>
        /// <param name="onProgress">进度回调（0~1），可为 null。</param>
        public async Task LoadSceneAsync(string location, int sceneMode = 0,
            bool activateOnLoad = true, uint priority = 0, IProgress<float> onProgress = null)
        {
            EnsureInitialized();

            if (string.IsNullOrEmpty(location))
            {
                throw new ArgumentNullException(nameof(location));
            }

            try
            {
                await helper.LoadSceneAsync(location, sceneMode, activateOnLoad, priority, onProgress);
                if (sceneMode == 0)
                {
                    loadedScenes.Clear();
                }
                loadedScenes.Add(location);
            }
            catch (Exception ex)
            {
                SceneLoadFailedEvent failedEvent = new SceneLoadFailedEvent(location, ex.Message);
                GetEventModule()?.FireSafely(failedEvent);
                throw;
            }
        }

        /// <summary>
        /// 异步卸载场景。
        /// </summary>
        /// <param name="location">场景资源路径。</param>
        public async Task UnloadSceneAsync(string location)
        {
            EnsureInitialized();

            await helper.UnloadSceneAsync(location);
            loadedScenes.Remove(location);
        }

        // ==================== 资源卸载 ====================

        /// <summary>
        /// 卸载资源，引用计数 -1。当计数归零时加入待回收队列，下一帧由 Update 释放。
        /// </summary>
        /// <param name="asset">LoadAssetAsync / LoadAssetSync 返回的资源对象。</param>
        public void UnloadAsset(object asset)
        {
            if (asset == null)
            {
                return;
            }

            // 查找对应的 CachedAsset
            lock (loadLock)
            {
                CachedAsset matchedAsset = null;
                foreach (KeyValuePair<AssetCacheKey, CachedAsset> kv in loadedAssets)
                {
                    if (!kv.Value.CanRelease && kv.Value.Asset == asset)
                    {
                        if (matchedAsset != null)
                        {
                            throw new RFrameworkException(
                                "UnloadAsset(object) is ambiguous for this asset. Use UnloadAsset<T>(location).");
                        }

                        matchedAsset = kv.Value;
                    }
                }

                if (matchedAsset != null)
                {
                    ReleaseReferenceUnsafe(matchedAsset);
                }
            }
        }

        /// <inheritdoc/>
        public void UnloadAsset<T>(string location) where T : class
        {
            if (string.IsNullOrEmpty(location))
            {
                throw new ArgumentNullException(nameof(location));
            }

            AssetCacheKey key = new AssetCacheKey(NormalizeLocation(location), typeof(T));
            lock (loadLock)
            {
                if (!loadedAssets.TryGetValue(key, out CachedAsset asset) || asset.CanRelease)
                {
                    throw new RFrameworkException(
                        string.Format("Resource '{0}' with type '{1}' is not loaded.", location, typeof(T).FullName));
                }

                ReleaseReferenceUnsafe(asset);
            }
        }

        /// <summary>
        /// 立即释放所有引用计数为 0 的资源。
        /// 同时处理待回收队列中的资源。
        /// </summary>
        public void UnloadUnusedAssets()
        {
            DrainReleases(int.MaxValue);
        }

        // ==================== 查询 ====================

        /// <summary>
        /// 检查资源是否存在且可用。
        /// </summary>
        /// <param name="location">资源路径。</param>
        /// <returns>存在返回 true，否则返回 false。</returns>
        public bool HasAsset(string location)
        {
            EnsureInitialized();

            string normalized = NormalizeLocation(location);
            lock (loadLock)
            {
                foreach (KeyValuePair<AssetCacheKey, CachedAsset> kv in loadedAssets)
                {
                    if (kv.Key.Location == normalized && !kv.Value.CanRelease)
                    {
                        return true;
                    }
                }
            }

            return helper.IsLocationValid(location);
        }

        /// <summary>
        /// 获取指定资源的下载大小（字节），用于判断是否需要下载。
        /// </summary>
        /// <param name="location">资源路径。</param>
        /// <returns>下载大小（字节）。</returns>
        public long GetDownloadSize(string location)
        {
            EnsureInitialized();
            return helper.GetDownloadSize(location);
        }

        /// <summary>
        /// 获取当前已加载资源的数量。
        /// </summary>
        public int LoadedAssetCount
        {
            get
            {
                lock (loadLock)
                {
                    int count = loadedAssets.Count;
                    foreach (CachedAsset queued in releaseQueue)
                        if (queued.CanRelease) count--;
                    return count;
                }
            }
        }

        /// <summary>
        /// 获取待加载资源数量（正在异步加载中的资源数）。
        /// </summary>
        public int LoadingAssetCount
        {
            get
            {
                lock (loadLock)
                {
                    return pendingLoads.Count;
                }
            }
        }

        // ==================== RFrameworkModule 生命周期 ====================

        /// <summary>
        /// 每帧轮询，处理待回收资源的释放。
        /// 每帧最多释放 5 个，避免尖峰。
        /// </summary>
        /// <param name="elapseSeconds">逻辑流逝时间。</param>
        /// <param name="realElapseSeconds">真实流逝时间。</param>
        internal override void Tick(float elapseSeconds, float realElapseSeconds)
        {
            DrainReleases(5);
        }

        private void DrainReleases(int limit)
        {
            lock (loadLock) limit = Math.Min(limit, releaseQueue.Count);
            while (limit-- > 0)
            {
                CachedAsset asset;
                lock (loadLock)
                {
                    if (releaseQueue.Count == 0) break;
                    asset = releaseQueue.Dequeue();
                    asset.Queued = false;
                    if (!asset.CanRelease) continue;
                    loadedAssets.Remove(asset.Key);
                }

                ReleaseCachedAsset(asset);
            }
        }

        /// <summary>
        /// 关闭并清理资源模块。释放所有缓存资源，销毁底层资源系统。
        /// </summary>
        internal override void Stop()
        {
            // 先标记关闭，阻止仍在进行的加载发布缓存。
            isShutdown = true;

            // 释放所有缓存的资源句柄
            List<CachedAsset> assetsToRelease;
            List<PendingLoad> pending;
            lock (loadLock)
            {
                assetsToRelease = new List<CachedAsset>(loadedAssets.Values);
                loadedAssets.Clear();
                pending = new List<PendingLoad>(pendingLoads.Values);
                foreach (PendingLoad batch in pending)
                    foreach (var waiter in batch.Waiters) waiter.TrySetCanceled();
                pendingLoads.Clear();
                releaseQueue.Clear();
            }

            foreach (PendingLoad batch in pending)
            {
                try { batch.Cancellation.Cancel(); }
                catch (ObjectDisposedException) { }
            }

            foreach (CachedAsset asset in assetsToRelease)
            {
                ReleaseCachedAsset(asset);
            }

            loadedScenes.Clear();

            // 销毁底层资源系统（释放所有场景句柄、移除资源包裹并销毁辅助器）。
            helper?.Destroy();
            isInitialized = false;
            initializationTask = null;
        }

        // ==================== 私有方法 ====================

        /// <summary>
        /// 检查模块是否已初始化，未初始化时抛出异常。
        /// </summary>
        private void EnsureInitialized()
        {
            if (!isInitialized)
            {
                throw new InvalidOperationException(
                    "ResourceModule: Not initialized. Call InitializeAsync() first.");
            }
        }

        /// <summary>
        /// 检查辅助器是否已设置，未设置时抛出异常。
        /// </summary>
        private void EnsureHelper()
        {
            if (helper == null)
            {
                throw new RFrameworkException("ResourceModule: Helper not set. Call SetHelper() before InitializeAsync.");
            }
        }
        private string NormalizeLocation(string location)
        {
            return helper is IResourceLocationNormalizer normalizer
                ? normalizer.NormalizeLocation(location) : location;
        }

        private void ReleaseReferenceUnsafe(CachedAsset asset)
        {
            asset.RefCount--;
            // 延迟回收期间保留索引，重新加载可直接复用原句柄。
            if (asset.RefCount == 0 && !asset.Queued && !isShutdown)
            {
                asset.Queued = true;
                releaseQueue.Enqueue(asset);
            }
        }

        /// <summary>
        /// 释放缓存的资源对象，通知辅助器释放底层资源并清空引用。
        /// </summary>
        /// <param name="asset">要释放的缓存资源。</param>
        private void ReleaseCachedAsset(CachedAsset asset)
        {
            if (asset == null)
            {
                return;
            }

            helper?.ReleaseAsset(asset.Location, asset.AssetType);

            asset.Asset = null;
        }


        /// <summary>
        /// 惰性获取事件模块引用。
        /// 通过 RFrameworkModuleHost.Get 获取，若事件模块尚未就绪则返回 null。
        /// </summary>
        /// <returns>事件模块实例，未就绪时为 null。</returns>
        private IEventModule GetEventModule()
        {
            if (eventModule == null)
            {
                try
                {
                    eventModule = RFrameworkModuleHost.Get<IEventModule>();
                }
                catch
                {
                    // 事件模块未就绪时静默处理，不影响核心加载流程
                    return null;
                }
            }

            return eventModule;
        }

        /// <summary>
        /// 分发资源加载失败事件。
        /// 事件模块未就绪时静默跳过。
        /// </summary>
        /// <typeparam name="T">资源类型。</typeparam>
        /// <param name="location">资源路径。</param>
        /// <param name="errorMessage">失败原因。</param>
        private void FireLoadFailedEvent<T>(string location, string errorMessage)
        {
            IEventModule evt = GetEventModule();
            if (evt == null)
            {
                return;
            }

            ResourceLoadFailedEvent failedEvent = new ResourceLoadFailedEvent(location, typeof(T), errorMessage);
            evt.FireSafely(failedEvent);
        }
    }
}
