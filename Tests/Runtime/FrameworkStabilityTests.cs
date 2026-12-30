#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using RFramework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityRFramework.Runtime;
using Object = UnityEngine.Object;

namespace UnityRFramework.Tests
{
    /// <summary>开发宿主 PlayMode 跨模块循环，使用真实场景、Resources 和独立存档。</summary>
    public sealed class FrameworkStabilityTests
    {
        private const string Folder = "Assets/UnityRFramework/Tests/Runtime/";
        private const string Boot = Folder + "StabilityBoot.unity";
        private const string Level = "StabilityLevel";
        private const string Panel = "UIAcceptance/PanelB";
        private const string Table = "ConfigPipelineAcceptance/Config/Json/Acceptance_Action";
        private const int Batch = 10;
        private string directory;
        private int frameRate;
        private float timeScale;
        private int sleepTimeout;
        private bool background;
        private LogType logFilter;

        // 只替换场景地址解析，不改宿主的启动场景、构建列表或用户存档。
        private sealed class FixtureScenes : SceneManagerAPI
        {
            protected override AsyncOperation LoadSceneAsyncByNameOrIndex(
                string name, int index, LoadSceneParameters parameters, bool immediate)
            {
                if (index == 0 && parameters.loadSceneMode == LoadSceneMode.Single && immediate)
                {
                    EditorSceneManager.LoadSceneInPlayMode(Boot, parameters);
                    return null;
                }
                if (name == Level && parameters.loadSceneMode == LoadSceneMode.Additive)
                {
                    return EditorSceneManager.LoadSceneAsyncInPlayMode(Folder + Level + ".unity", parameters);
                }
                throw new InvalidOperationException($"非测试场景加载请求：{name} / {index}");
            }
        }

        [Serializable]
        private sealed class ProgressData
        {
            public int Score;
        }

        /// <summary>日常回归：首轮建档，下一轮必须接到上一局的存档。</summary>
        [UnityTest]
        public IEnumerator RestartAndResume() => Run(2, true);

        /// <summary>仅按名称显式运行，避免日常回归都承担百轮场景切换成本。</summary>
        [UnityTest, Category("Stability"), Explicit, Timeout(600000)]
        public IEnumerator HundredRounds() => Run(100, true);

        /// <summary>同一组模块连续运行，防止重启掩盖单局资源、订阅和实体组残留。</summary>
        [UnityTest, Category("Stability"), Explicit, Timeout(600000)]
        public IEnumerator HundredRoundsWithoutRestart() => Run(100, false);

        /// <summary>单独选中本用例运行，按分钟间隔交替执行关卡和空闲等待。</summary>
        [UnityTest, Category("Soak"), Explicit, Timeout(9 * 60 * 60 * 1000)]
        public IEnumerator EightHourSoak() => Run(480, false, 60f);

        private IEnumerator Run(int rounds, bool restart, float interval = 0f)
        {
            Assert.IsNull(SceneManagerAPI.overrideAPI);
            Assert.Zero(UnityRFrameworkRuntime.ComponentCount);
            Assert.Zero(RFrameworkModuleHost.Count);
            frameRate = Application.targetFrameRate;
            timeScale = Time.timeScale;
            sleepTimeout = Screen.sleepTimeout;
            background = Application.runInBackground;
            logFilter = Debug.unityLogger.filterLogType;
            directory = Path.Combine(Application.temporaryCachePath, "URF-" + Guid.NewGuid().ToString("N"));
            // 压测时减少控制台留存的启动日志，始终保留警告、错误和异常。
            if (rounds > 2) Debug.unityLogger.filterLogType = LogType.Warning;
            byte[] key = ProjectSaveKeyProvider.GenerateFile();
            var retired = new List<WeakReference>();
            SceneManagerAPI.overrideAPI = new FixtureScenes();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Boot, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            int components = UnityRFrameworkRuntime.ComponentCount;
            Assert.Greater(components, 0);
            double started = Time.realtimeSinceStartupAsDouble;
            for (int round = 1; round <= rounds; round++)
            {
                var previous = GameEntry.Framework;
                Assert.IsTrue(previous != null);
                yield return Wait(PlayRound(round, key));
                if (restart)
                {
                    retired.Add(new WeakReference(RFrameworkModuleHost.GetExisting<IResourceModule>()));
                    retired.Add(new WeakReference(RFrameworkModuleHost.GetExisting<IUIModule>()));
                    retired.Add(new WeakReference(RFrameworkModuleHost.GetExisting<IEntityModule>()));
                    retired.Add(new WeakReference(RFrameworkModuleHost.GetExisting<IEventModule>()));
                    retired.Add(new WeakReference(RFrameworkModuleHost.GetExisting<ISceneModule>()));
                    retired.Add(new WeakReference(RFrameworkModuleHost.GetExisting<IStorageModule>()));
                    GameEntry.Restart();
                    Assert.Zero(UnityRFrameworkRuntime.ComponentCount);
                    Assert.Zero(RFrameworkModuleHost.Count);
                    Assert.IsNull(GameEntry.Framework);
                    yield return null;
                    yield return null;
                    Assert.IsTrue(previous == null, $"第 {round} 轮旧入口未销毁");
                }
                else
                {
                    Assert.AreSame(previous, GameEntry.Framework);
                    Assert.AreEqual(6, RFrameworkModuleHost.Count);
                }
                while (Time.realtimeSinceStartupAsDouble - started < round * interval)
                {
                    yield return new WaitForSecondsRealtime(1f);
                }
                Assert.IsTrue(GameEntry.Framework != null);
                Assert.AreEqual(components, UnityRFrameworkRuntime.ComponentCount);
                Assert.AreEqual(Boot, SceneManager.GetActiveScene().path);
                Assert.AreEqual(1, SceneManager.sceneCount);
                Assert.Zero(GameEntry.Event.HandlerCount);
                Assert.Zero(GameEntry.Event.AsyncEventCount);
                Assert.Zero(GameEntry.Entity.EntityGroupCount);
                if (round == 1 || round % 20 == 0 || round == rounds)
                {
                    Assert.AreEqual(1, Object.FindObjectsOfType<UnityRFrameworkController>(true).Length);
                    Assert.Zero(Object.FindObjectsOfType<UIForm>(true).Length);
                    Assert.Zero(Object.FindObjectsOfType<Entity>(true).Length);
                    // 这里测量的是整个编辑器的托管内存。运行中只从 Editor.log 观察进度，避免 Unity Skills 查询补载历史日志。
                    long retained = GC.GetTotalMemory(true);
                    // 保守 GC 可能暂时留住刚结束的一轮，只记录弱引用存活数，不据此断言泄漏。
                    int alive = retired.Count - retired.RemoveAll(item => !item.IsAlive);
                    Debug.unityLogger.filterLogType = logFilter;
                    Debug.Log($"[URF-Stability] rounds={round} restart={restart} retained={retained} " +
                        $"allocated={Profiler.GetTotalAllocatedMemoryLong()} retiredAlive={alive} gc0={GC.CollectionCount(0)}");
                    if (rounds > 2) Debug.unityLogger.filterLogType = LogType.Warning;
                }
            }
        }

        private async Task PlayRound(int round, byte[] key)
        {
            await GameEntry.Resource.InitializeAsync();
            int loaded = 0;
            void OnLoaded(LoadSceneSuccessEvent _) => loaded++;
            GameEntry.Event.Subscribe<LoadSceneSuccessEvent>(OnLoaded);
            await GameEntry.Scene.LoadSceneAsync(Level, (int)LoadSceneMode.Additive);
            GameEntry.Event.Unsubscribe<LoadSceneSuccessEvent>(OnLoaded);
            Assert.AreEqual(1, loaded);
            Assert.AreEqual(1, GameEntry.Scene.LoadedSceneCount);
            Assert.IsTrue(SceneManager.GetSceneByName(Level).isLoaded);

            var group = GameEntry.Entity.CreateEntityGroup("Actors", 60f, Batch, 60f);
            var instances = new HashSet<GameObject>();
            for (int wave = 0; wave < Batch; wave++)
            {
                var data = await GameEntry.Resource.LoadAssetAsync<TextAsset>(Table);
                Assert.IsTrue(data != null && data.text.Length > 0);
                GameEntry.Resource.UnloadAsset(data);
                var form = await GameEntry.UI.OpenUIFormAsync(Panel);
                Assert.IsTrue(form.IsOpened);
                for (int id = 1; id <= Batch; id++)
                {
                    var actor = await GameEntry.Entity.ShowEntityAsync(id, Panel, group.Name);
                    instances.Add((GameObject)actor.Handle);
                }
                Assert.AreEqual(Batch, group.EntityCount);
                Assert.AreEqual(Batch, instances.Count, "实体应复用第一波的实例。");
                GameEntry.UI.CloseUIForm(Panel);
                GameEntry.Entity.HideAllLoadedEntities();
                // Hide 先出队活动实体；下一次框架 Tick 才完成回收，不手动驱动第二次 Tick。
                int frame = Time.frameCount;
                while (Time.frameCount == frame) await Task.Yield();
                GameEntry.Resource.UnloadUnusedAssets();
                Assert.Zero(GameEntry.UI.UIFormCount);
                Assert.Zero(GameEntry.Entity.EntityCount);
                Assert.Zero(GameEntry.Entity.LoadingEntityCount);
                Assert.AreEqual(Batch, group.CachedEntityCount);
                Assert.AreEqual(1, GameEntry.Resource.LoadedAssetCount, "只应保留缓存实体持有的资源。");
            }
            Assert.IsTrue(GameEntry.Entity.DestroyEntityGroup(group.Name));
            GameEntry.Resource.UnloadUnusedAssets();
            Assert.Zero(GameEntry.Resource.LoadedAssetCount);
            Assert.Zero(GameEntry.Resource.LoadingAssetCount);
            await GameEntry.Scene.UnloadSceneAsync(Level);
            Assert.IsFalse(SceneManager.GetSceneByName(Level).isLoaded);
            Assert.Zero(GameEntry.Scene.LoadedSceneCount);
            Assert.Zero(GameEntry.Scene.LoadingSceneCount);
            foreach (GameObject instance in instances)
            {
                Assert.IsTrue(instance == null, "销毁实体组并退出关卡后，缓存实例仍未销毁。");
            }

            var storage = RFrameworkModuleHost.GetExisting<IStorageModule>();
            if (storage == null)
            {
                var helper = GameEntry.Framework.gameObject.AddComponent<DefaultStorageHelper>();
                helper.Initialize(directory);
                storage = RFrameworkModuleHost.Get<IStorageModule>();
                storage.SetHelper(helper);
                storage.SetSerializer(new JsonStorageSerializer());
                storage.SetDataProtector(new DefaultDataProtector(new ProjectSaveKeyProvider(key)));
            }
            await CheckSaves(storage, (round - 1) * Batch);
            Assert.AreEqual(2, Directory.GetFiles(directory).Length, "只允许保留一份主档和一份备份。");
        }

        private static async Task CheckSaves(IStorageModule storage, int previous)
        {
            var options = new StorageOptions
            {
                ProtectionMode = StorageProtectionMode.EncryptedAndAuthenticated,
                CompressionMode = StorageCompressionMode.GZip,
                RecoverFromBackup = false
            };
            if (previous > 0)
            {
                var resumed = await storage.LoadAsync<ProgressData>(StorageSlotNames.AutoSave, options).ConfigureAwait(false);
                Assert.IsTrue(resumed.Succeeded, resumed.Message);
                Assert.AreEqual(previous, resumed.Data.Score);
            }
            for (int score = previous + 1; score <= previous + Batch; score++)
            {
                var saved = await storage.SaveAutoAsync(new ProgressData { Score = score }, options).ConfigureAwait(false);
                Assert.IsTrue(saved.Succeeded, saved.Message);
                var primary = await storage.LoadAsync<ProgressData>(StorageSlotNames.AutoSave, options).ConfigureAwait(false);
                Assert.IsTrue(primary.Succeeded, primary.Message);
                Assert.AreEqual(score, primary.Data.Score);
                if (score == 1) continue;
                var backup = await storage.LoadBackupAsync<ProgressData>(StorageSlotNames.AutoSave, options).ConfigureAwait(false);
                Assert.IsTrue(backup.Succeeded && backup.RecoveredFromBackup, backup.Message);
                Assert.AreEqual(score - 1, backup.Data.Score);
            }
        }

        private static IEnumerator Wait(Task task)
        {
            while (!task.IsCompleted) yield return null;
            task.GetAwaiter().GetResult();
        }

        /// <summary>即便断言失败也撤销场景重定向，清除本次随机目录与框架状态。</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (directory == null) yield break;
            SceneManagerAPI.overrideAPI = null;
            Debug.unityLogger.filterLogType = logFilter;
            UnityRFrameworkRuntime.Shutdown(UnityRFrameworkShutdownMode.Destroy);
            Time.timeScale = timeScale;
            Application.targetFrameRate = frameRate;
            Application.runInBackground = background;
            Screen.sleepTimeout = sleepTimeout;
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            directory = null;
            yield return null;
        }
    }
}
#endif
