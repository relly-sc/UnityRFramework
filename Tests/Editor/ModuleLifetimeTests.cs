using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RFramework;
using UnityEngine.TestTools;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>用受控的加载、连接完成顺序验证生命周期，不访问真实资源和网络。</summary>
    public sealed class ModuleLifetimeTests
    {
        private IResourceModule resources;
        private Loader loader;

        [SetUp]
        public void SetUp()
        {
            RFrameworkModuleHost.StopAll();
            resources = RFrameworkModuleHost.Get<IResourceModule>();
            loader = new Loader();
            resources.SetHelper(loader);
            resources.InitializeAsync().GetAwaiter().GetResult();
        }

        [TearDown]
        public void TearDown() => RFrameworkModuleHost.StopAll();

        [Test]
        public void DebuggerDoesNotCreateMissingModules()
        {
            int count = RFrameworkModuleHost.Count;
            var infos = new List<Runtime.IDebuggerInfo>();
            Runtime.DebuggerOverlay.CollectModuleInfos(infos);
            Assert.AreEqual(count, RFrameworkModuleHost.Count);
            Assert.IsNull(RFrameworkModuleHost.GetExisting<INetworkModule>());
            Assert.IsTrue(infos.Exists(info => info.GetModuleName() == "Resource"));
        }

        [Test]
        public void FileExtensionsAreDistinctAndReacquiringCancelsRelease()
        {
            object first = resources.LoadAssetSync<object>("a/key.json");
            Assert.AreEqual("a/key.bytes", resources.LoadAssetSync<object>("a/key.bytes"));
            resources.UnloadAsset<object>("a/key.json");
            Assert.AreSame(first, resources.LoadAssetSync<object>("a/key.json"));
            RFrameworkModuleHost.Tick(0, 0);
            Assert.IsEmpty(loader.Released);
            resources.UnloadAsset<object>("a/key.json");
            resources.UnloadUnusedAssets();
            CollectionAssert.AreEqual(new[] { "a/key.json" }, loader.Released);
        }

        [UnityTest]
        public IEnumerator SharedLoadReservesReferencesBeforeResumingWaiters()
        {
            using var cancellation = new CancellationTokenSource();
            var cancelled = resources.LoadAssetAsync<object>("asset", 0, cancellation.Token);
            var first = resources.LoadAssetAsync<object>("asset");
            var second = resources.LoadAssetAsync<object>("asset");
            cancellation.Cancel();
            loader.Complete("asset");
            yield return Wait(first);
            Assert.AreEqual("asset", first.Result);
            resources.UnloadAsset<object>("asset");
            resources.UnloadUnusedAssets();
            yield return Wait(second);
            Assert.IsTrue(cancelled.IsCanceled);
            Assert.AreEqual("asset", second.Result);
            Assert.IsEmpty(loader.Released);
            resources.UnloadAsset<object>("asset");
            resources.UnloadUnusedAssets();
            Assert.AreEqual(1, loader.Released.Count);
        }

        [UnityTest]
        public IEnumerator ImmediateRetryDoesNotJoinCancelledRequest()
        {
            yield return CancelAndRetry(0);
        }

        /// <summary>同一个地址重复取消并重试，旧请求晚到时不能串用或积累引用。</summary>
        [UnityTest, Category("Stability"), Explicit]
        public IEnumerator RepeatedCancellationReleasesEveryLateAsset()
        {
            for (int i = 0; i < 500; i++)
            {
                yield return CancelAndRetry(i * 2);
                Assert.Zero(resources.LoadedAssetCount);
                Assert.Zero(resources.LoadingAssetCount);
            }
        }

        private IEnumerator CancelAndRetry(int releasedBefore)
        {
            using var cancellation = new CancellationTokenSource();
            var first = resources.LoadAssetAsync<object>("retry", 0, cancellation.Token);
            cancellation.Cancel();
            var retry = resources.LoadAssetAsync<object>("retry");
            // 模拟底层未及时响应取消，旧请求仍返回已持有的资源。
            loader.Complete("retry");
            yield return Wait(first);
            Assert.IsTrue(first.IsCanceled);
            float deadline = UnityEngine.Time.realtimeSinceStartup + 5f;
            while (!loader.Pending("retry") && !retry.IsCompleted)
            {
                Assert.Less(UnityEngine.Time.realtimeSinceStartup, deadline);
                yield return null;
            }
            Assert.IsTrue(loader.Pending("retry"), "重试必须发起独立加载。");
            Assert.AreEqual(releasedBefore + 1, loader.Released.Count);
            loader.Complete("retry");
            yield return Wait(retry);
            Assert.AreEqual("retry", retry.Result);
            resources.UnloadAsset<object>("retry");
            resources.UnloadUnusedAssets();
            Assert.AreEqual(releasedBefore + 2, loader.Released.Count);
        }

        [Test]
        public void SingleReplacesAdditiveSceneRecords()
        {
            var scene = RFrameworkModuleHost.Get<ISceneModule>();
            scene.SetDependencies(resources, null);
            scene.LoadSceneAsync("Hall").GetAwaiter().GetResult();
            scene.LoadSceneAsync("Overlay", 1).GetAwaiter().GetResult();
            scene.LoadSceneAsync("Battle").GetAwaiter().GetResult();
            CollectionAssert.AreEqual(new[] { "Battle" }, scene.GetLoadedSceneNames());
            scene.LoadSceneAsync("Overlay", 1).GetAwaiter().GetResult();
        }

        [UnityTest]
        public IEnumerator SupersededAndStoppedBgmCannotPlay()
        {
            var audio = RFrameworkModuleHost.Get<IAudioModule>();
            audio.SetDependencies(resources);
            audio.SetHelper(loader);
            var a = audio.PlayBgmAsync("a");
            var b = audio.PlayBgmAsync("b");
            loader.Complete("b");
            yield return Wait(b);
            Assert.IsTrue(b.Status == TaskStatus.RanToCompletion);
            loader.Complete("a");
            yield return Wait(a);
            Assert.IsTrue(a.IsCanceled);
            var c = audio.PlayBgmAsync("c");
            audio.StopBgm();
            loader.Complete("c");
            yield return Wait(c);
            Assert.IsTrue(c.IsCanceled);
            CollectionAssert.AreEqual(new[] { "b" }, loader.Played);
            resources.UnloadUnusedAssets();
            CollectionAssert.AreEquivalent(new[] { "a", "c" }, loader.Released);
        }

        [Test]
        public void CancelAndRemoveCannotLeaveConnectionsAlive()
        {
            var network = RFrameworkModuleHost.Get<INetworkModule>();
            var channel = network.CreateChannel("game");
            var helper = new Transport();
            channel.SetHelper(helper);
            Assert.IsTrue(channel.ConnectAsync("local", 1, new CancellationToken(true)).IsCanceled);
            Assert.Zero(helper.Attempts);
            using var ct = new CancellationTokenSource();
            var first = channel.ConnectAsync("local", 1, ct.Token);
            var stale = helper.OnConnected;
            stale();
            ct.Cancel();
            channel.Update(0, 0);
            Assert.IsTrue(first.IsCanceled);
            Assert.IsFalse(channel.IsConnected);
            var second = channel.ConnectAsync("local", 1);
            stale();
            channel.Update(0, 0);
            Assert.IsFalse(second.IsCompleted);
            network.RemoveChannel("game");
            Assert.IsTrue(second.IsCanceled);
        }

        [Test]
        public void FailedCallbacksDiscardBrokenPoolObjects()
        {
            int destroyed = 0;
            var pools = RFrameworkModuleHost.Get<IPoolModule>();
            var pool = pools.CreatePool("spawn", () => new object(),
                onSpawn: _ => throw new InvalidOperationException(), onDestroy: _ => destroyed++);
            Assert.Throws<InvalidOperationException>(() => pool.Spawn());
            Assert.Zero(pool.TotalCount);
            pool = pools.CreatePool("unspawn", () => new object(),
                onUnspawn: _ => throw new InvalidOperationException(), onDestroy: _ => destroyed++);
            Assert.Throws<InvalidOperationException>(() => pool.Unspawn(pool.Spawn()));
            Assert.Zero(pool.TotalCount);
            Assert.AreEqual(2, destroyed);
        }

        private static IEnumerator Wait(Task task)
        {
            DateTime timeout = DateTime.UtcNow.AddSeconds(5);
            while (!task.IsCompleted)
            {
                Assert.Less(DateTime.UtcNow, timeout);
                yield return null;
            }
        }

        private sealed class Transport : INetworkHelper
        {
            public int Attempts;
            public bool IsConnected => false;
            public Action<int, byte[]> OnReceive { get; set; }
            public Action OnConnected { get; set; }
            public Action OnDisconnected { get; set; }
            public Action<string> OnError { get; set; }
            public void Connect(string ip, int port) => Attempts++;
            public void Disconnect() => OnDisconnected?.Invoke();
            public void Send(int id, byte[] data) { }
            public void Update() { }
        }

        private sealed class Loader : IResourceHelper, IAudioHelper
        {
            private readonly Dictionary<string, TaskCompletionSource<object>> requests =
                new Dictionary<string, TaskCompletionSource<object>>();
            public readonly List<string> Released = new List<string>();
            public readonly List<object> Played = new List<object>();
            public bool Pending(string name) => requests.ContainsKey(name);
            public void Complete(string name)
            {
                var request = requests[name];
                requests.Remove(name);
                request.SetResult(name);
            }
            public Task InitializeAsync(string name, ResourcePlayMode mode, string host, string fallback) => Task.CompletedTask;
            public void Destroy() { }
            public Task<object> LoadAssetAsync(string name, Type type, uint priority, CancellationToken ct, IProgress<float> progress)
            {
                var request = new TaskCompletionSource<object>();
                requests.Add(name, request);
                return request.Task;
            }
            public object LoadAssetSync(string name, Type type) => name;
            public void ReleaseAsset(string name, Type type) => Released.Add(name);
            public Task LoadSceneAsync(string name, int mode, bool activate, uint priority, IProgress<float> progress) => Task.CompletedTask;
            public Task UnloadSceneAsync(string name) => Task.CompletedTask;
            public bool IsLocationValid(string name) => true;
            public long GetDownloadSize(string name) => 0;
            public void PlayBgm(object asset, float volume, bool loop, float fade, float delay, Action callback) => Played.Add(asset);
            public void StopBgm(float fade) { }
            public void PauseBgm() { }
            public void ResumeBgm() { }
            public void SetBgmVolume(float volume) { }
            public void PlaySfx(int id, object asset, float volume, float delay, Action callback) { }
            public void StopSfx(int id) { }
            public void StopAllSfx() { }
            public void PlayUI(object asset, float volume) { }
        }
    }
}
