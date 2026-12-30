using System.Collections.Generic;
using RFramework;
using UnityEngine;

namespace UnityRFramework.Runtime
{
    /// <summary>
    /// 有限状态机组件。作为 FsmModule 的运行时包装层，
    /// 绑定 Unity 生命周期，暴露 Inspector 统计信息，管理 FSM 实例的创建与销毁。
    /// </summary>
    /// <remarks>
    /// 设计约束：不包含业务逻辑（逻辑在 FsmModule 中）。
    /// </remarks>
    [AddComponentMenu("UnityRFramework/Fsm")]
    [DisallowMultipleComponent]
    public sealed class FsmComponent : UnityRFrameworkComponent
    {
        /// <summary>
        /// 有限状态机模块引用，由 Awake 从 RFrameworkModuleHost 获取并缓存。
        /// </summary>
        private IFsmModule fsmModule;
        private readonly HashSet<IFsm> owned = new HashSet<IFsm>();

        /// <summary>
        /// 获取当前活跃的 FSM 实例总数。
        /// </summary>
        public int FsmCount
        {
            get { return fsmModule != null ? fsmModule.FsmCount : 0; }
        }

        protected override void Awake()
        {
            base.Awake();
            fsmModule = RFrameworkModuleHost.Get<IFsmModule>();
        }

        /// <inheritdoc cref="IFsmModule.CreateFsm{TOwner}"/>
        public IFsm CreateFsm<TOwner>(TOwner owner, params IFsmState[] states) where TOwner : class
        {
            IFsm fsm = fsmModule.CreateFsm(owner, states);
            owned.Add(fsm);
            return fsm;
        }

        /// <inheritdoc cref="IFsmModule.DestroyFsm"/>
        public bool DestroyFsm(IFsm fsm)
        {
            owned.Remove(fsm);
            return fsmModule.DestroyFsm(fsm);
        }

        /// <summary>请求销毁本组件创建的所有业务状态机，下一轮更新完成清理，不影响 Procedure 内部状态机。</summary>
        public void DestroyAllFsms()
        {
            foreach (IFsm fsm in owned) fsmModule.DestroyFsm(fsm);
            owned.Clear();
        }
    }
}
