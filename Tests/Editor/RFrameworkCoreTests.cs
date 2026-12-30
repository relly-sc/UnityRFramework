using System.Collections.Generic;
using NUnit.Framework;
using RFramework;
using UnityRFramework.Runtime;

namespace UnityRFramework.Editor.Tests
{
    /// <summary>
    /// 模块调度与日志桥接的最小核心契约测试。
    /// </summary>
    public sealed class RFrameworkCoreTests
    {
        private sealed class State : FsmStateBase
        {
            public int ShutdownCount { get; private set; }
            public override void OnDestroy() => ShutdownCount++;
        }

        [Test]
        public void PublicComponentsCheckEventsAndDestroyOnlyOwnedFsms()
        {
            var owner = new UnityEngine.GameObject("ComponentApiTest");
            owner.SetActive(false);
            try
            {
                const System.Reflection.BindingFlags flags =
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var events = owner.AddComponent<EventComponent>();
                typeof(EventComponent).GetField("eventModule", flags).SetValue(events, RFrameworkModuleHost.Get<IEventModule>());
                System.Action<int> handler = _ => { };
                events.Subscribe(handler);
                Assert.IsTrue(events.Check(handler));
                events.Unsubscribe(handler);
                Assert.IsFalse(events.Check(handler));

                var module = RFrameworkModuleHost.Get<IFsmModule>();
                var component = owner.AddComponent<FsmComponent>();
                typeof(FsmComponent).GetField("fsmModule", flags).SetValue(component, module);
                var other = new State();
                var first = new State();
                var second = new State();
                module.CreateFsm(this, other);
                component.CreateFsm(this, first);
                RFrameworkModuleHost.Tick(0f, 0f);
                component.CreateFsm(this, second);
                component.DestroyAllFsms();
                component.DestroyAllFsms();
                RFrameworkModuleHost.Tick(0f, 0f);
                Assert.AreEqual(1, component.FsmCount);
                Assert.AreEqual(0, other.ShutdownCount);
                Assert.AreEqual(1, first.ShutdownCount);
                Assert.AreEqual(1, second.ShutdownCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        [TearDown]
        public void TearDown()
        {
            RFrameworkLog.Clear();
            try
            {
                RFrameworkModuleHost.StopAll();
            }
            catch (RFrameworkException)
            {
                // 测试清理继续执行，具体停止错误由对应测试断言。
            }
        }

        /// <summary>验证模块可缓存、统一停止，并在停止后重新创建。</summary>
        [Test]
        public void RFrameworkModuleHostCanStopAndRecreateModules()
        {
            IPoolModule first = RFrameworkModuleHost.Get<IPoolModule>();

            Assert.AreSame(first, RFrameworkModuleHost.Get<IPoolModule>());
            Assert.AreEqual(1, RFrameworkModuleHost.Count);

            RFrameworkModuleHost.Tick(0.016f, 0.016f);
            RFrameworkModuleHost.StopAll();

            Assert.AreEqual(0, RFrameworkModuleHost.Count);
            Assert.AreNotSame(first, RFrameworkModuleHost.Get<IPoolModule>());
        }

        /// <summary>验证所有内置模块均有显式创建入口，避免 IL2CPP 裁剪反射实现。</summary>
        [Test]
        public void RFrameworkModuleHostCanCreateEveryBuiltInModule()
        {
            Assert.NotNull(RFrameworkModuleHost.Get<IAudioModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IConfigModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IDownloadModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IEntityModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IEventModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IFsmModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<ILocalizationModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<INetworkModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IPoolModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IProcedureModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IResourceModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<ISceneModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IStorageModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<ITimerModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IUIModule>());
            Assert.NotNull(RFrameworkModuleHost.Get<IWebRequestModule>());
            Assert.AreEqual(16, RFrameworkModuleHost.Count);
        }

        /// <summary>验证强制日志与关闭后安全日志具有不同失败语义。</summary>
        [Test]
        public void LogHelperSupportsRequiredAndSafeWrites()
        {
            RecordingLogHelper helper = new RecordingLogHelper();
            RFrameworkLog.SetHelper(helper);

            RFrameworkLog.Write(LogLevel.Info, "Value {0}", 7);
            Assert.AreEqual("Value 7", helper.Messages[0]);

            RFrameworkLog.Clear();
            Assert.IsTrue(helper.IsDisposed);
            Assert.IsFalse(RFrameworkLog.TryWrite(LogLevel.Warning, "late"));
            Assert.Throws<RFrameworkException>(() =>
                RFrameworkLog.Write(LogLevel.Error, "required"));
        }

        private sealed class RecordingLogHelper : ILogHelper
        {
            public readonly List<string> Messages = new List<string>();

            public bool IsDisposed { get; private set; }

            public void Write(LogLevel level, string message)
            {
                Messages.Add(message);
            }

            public void Dispose()
            {
                IsDisposed = true;
            }
        }
    }
}
