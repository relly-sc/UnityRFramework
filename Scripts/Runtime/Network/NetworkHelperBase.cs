using RFramework;
using UnityEngine;

namespace UnityRFramework.Runtime
{
    /// <summary>
    /// 网络辅助器基类。
    /// 由通道统一轮询，避免 MonoBehaviour 自动调用同名方法。
    /// </summary>
    public abstract class NetworkHelperBase : MonoBehaviour, INetworkHelper
    {
        /// <inheritdoc/>
        public abstract void Connect(string ip, int port);

        /// <inheritdoc/>
        public abstract void Disconnect();

        /// <inheritdoc/>
        public abstract void Send(int msgId, byte[] body);

        /// <inheritdoc/>
        void INetworkHelper.Update() => Poll();

        /// <summary>由网络通道驱动一次接收队列处理。</summary>
        public abstract void Poll();

        /// <inheritdoc/>
        public abstract bool IsConnected { get; }

        /// <inheritdoc/>
        public System.Action<int, byte[]> OnReceive { get; set; }

        /// <inheritdoc/>
        public System.Action OnConnected { get; set; }

        /// <inheritdoc/>
        public System.Action OnDisconnected { get; set; }

        /// <inheritdoc/>
        public System.Action<string> OnError { get; set; }
    }
}
