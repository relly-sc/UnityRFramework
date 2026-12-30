using System;
using System.Collections.Generic;
using System.Linq;

namespace RFramework
{
    /// <summary>
    /// 泛型对象池实现。
    /// 使用 Stack 管理可用对象，HashSet 追踪活跃对象，
    /// 通过委托注入创建/回收/销毁行为。
    /// </summary>
    /// <typeparam name="T">池中对象类型，必须是引用类型。</typeparam>
    internal sealed class ObjectPool<T> : IObjectPool<T>, IObjectPoolBase where T : class
    {
        private readonly string name;
        private readonly Stack<T> available;
        private readonly HashSet<T> active;
        private readonly Func<T> createFunc;
        private readonly Action<T> onSpawn;
        private readonly Action<T> onUnspawn;
        private readonly Action<T> onDestroy;
        private readonly int capacity;
        private readonly bool autoPoolable;
        private bool isClearing;

        /// <summary>
        /// 初始化对象池的新实例。
        /// </summary>
        /// <param name="name">对象池名称。</param>
        /// <param name="createFunc">对象工厂。</param>
        /// <param name="onSpawn">取出回调。</param>
        /// <param name="onUnspawn">回收回调。</param>
        /// <param name="onDestroy">销毁回调。</param>
        /// <param name="capacity">容量上限。</param>
        public ObjectPool(string name, Func<T> createFunc, Action<T> onSpawn, Action<T> onUnspawn, Action<T> onDestroy, int capacity)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new RFrameworkException("Object pool name is invalid.");
            }

            if (createFunc == null)
            {
                throw new RFrameworkException("Create function is invalid.");
            }

            if (capacity <= 0)
            {
                throw new RFrameworkException("Object pool capacity must be greater than 0.");
            }

            this.name = name;
            this.createFunc = createFunc;
            this.onSpawn = onSpawn;
            this.onUnspawn = onUnspawn;
            this.onDestroy = onDestroy;
            this.capacity = capacity;

            available = new Stack<T>(capacity);
            active = new HashSet<T>();
            autoPoolable = typeof(IPoolable).IsAssignableFrom(typeof(T));
        }

        /// <summary>
        /// 获取对象池名称。
        /// </summary>
        public string Name
        {
            get { return name; }
        }

        /// <summary>
        /// 获取对象类型。
        /// </summary>
        public Type ObjectType
        {
            get { return typeof(T); }
        }

        /// <summary>
        /// 获取池中对象总数。
        /// </summary>
        public int TotalCount
        {
            get { return available.Count + active.Count; }
        }

        /// <summary>
        /// 获取可获取的对象数量。
        /// </summary>
        public int AvailableCount
        {
            get { return available.Count; }
        }

        /// <summary>
        /// 获取活跃对象数量。
        /// </summary>
        public int ActiveCount
        {
            get { return active.Count; }
        }

        /// <summary>
        /// 从池中获取对象。
        /// </summary>
        /// <returns>获取到的对象。</returns>
        public T Spawn()
        {
            if (isClearing)
            {
                throw new RFrameworkException(string.Format(
                    "Object pool '{0}' can not spawn objects while it is clearing.", name));
            }

            T obj;
            if (available.Count > 0)
            {
                obj = available.Pop();
            }
            else
            {
                obj = createFunc();
                if (obj == null)
                {
                    throw new RFrameworkException(string.Format("Object pool '{0}' create function returned null.", name));
                }
            }

            if (!active.Add(obj)) throw new RFrameworkException("Object is already active.");
            try
            {
                InvokeSpawn(obj);
                return obj;
            }
            catch (Exception failure)
            {
                if (active.Remove(obj)) DestroyFailedObject(obj, failure);
                throw;
            }
        }

        /// <summary>
        /// 回收对象到池中。
        /// </summary>
        /// <param name="obj">要回收的对象。</param>
        public void Unspawn(T obj)
        {
            if (obj == null)
            {
                throw new RFrameworkException("Can not unspawn null object.");
            }

            if (isClearing)
            {
                return;
            }

            if (!active.Remove(obj))
            {
                return;
            }

            InvokeUnspawn(obj);

            if (available.Count + active.Count >= capacity)
            {
                // 容量已满，直接销毁
                DestroyObject(obj);
                return;
            }

            available.Push(obj);
        }

        /// <summary>
        /// 预热对象池。
        /// </summary>
        /// <param name="count">预热数量。</param>
        public void Prewarm(int count)
        {
            if (count <= 0)
            {
                return;
            }

            int targetCount = Math.Min(count, capacity);
            int createCount = targetCount - available.Count - active.Count;
            if (createCount <= 0)
            {
                return;
            }

            for (int i = 0; i < createCount; i++)
            {
                T obj = createFunc();
                if (obj == null)
                {
                    throw new RFrameworkException(string.Format("Object pool '{0}' create function returned null during prewarm.", name));
                }

                InvokeUnspawn(obj);
                available.Push(obj);
            }
        }

        /// <summary>
        /// 释放所有未使用的对象。
        /// </summary>
        public void ReleaseUnused()
        {
            List<Exception> failures = null;
            while (available.Count > 0) TryDestroy(available.Pop(), ref failures);
            if (failures != null) throw new AggregateException(failures);
        }

        /// <summary>
        /// 清空对象池，销毁所有对象。
        /// </summary>
        public void Clear()
        {
            if (isClearing)
            {
                return;
            }

            isClearing = true;
            try
            {
                T[] activeSnapshot = active.ToArray();
                T[] availableSnapshot = available.ToArray();
                active.Clear();
                available.Clear();

                List<Exception> failures = null;
                foreach (T obj in activeSnapshot) TryDestroy(obj, ref failures);
                foreach (T obj in availableSnapshot) TryDestroy(obj, ref failures);
                if (failures != null) throw new AggregateException(failures);
            }
            finally
            {
                isClearing = false;
            }
        }

        /// <summary>
        /// 获取对象名（调试用）。
        /// </summary>
        public override string ToString()
        {
            return string.Format("ObjectPool<{0}>({1}) Total:{2} Available:{3} Active:{4}",
                typeof(T).Name, name, TotalCount, available.Count, active.Count);
        }

        /// <summary>
        /// 调用 Spawn 回调。
        /// 优先使用 autoPoolable（IPoolable 接口），其次使用 onSpawn 委托。
        /// </summary>
        private void InvokeSpawn(T obj)
        {
            if (autoPoolable)
            {
                ((IPoolable)obj).OnSpawn();
            }

            if (onSpawn != null)
            {
                onSpawn(obj);
            }
        }

        /// <summary>
        /// 调用 Unspawn 回调。
        /// 优先使用 autoPoolable（IPoolable 接口），其次使用 onUnspawn 委托。
        /// </summary>
        private void InvokeUnspawn(T obj)
        {
            try
            {
                if (autoPoolable) ((IPoolable)obj).OnUnspawn();
                onUnspawn?.Invoke(obj);
            }
            catch (Exception failure)
            {
                DestroyFailedObject(obj, failure);
                throw;
            }
        }

        private void DestroyFailedObject(T obj, Exception failure)
        {
            try { DestroyObject(obj); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
        }

        private void TryDestroy(T obj, ref List<Exception> failures)
        {
            try { DestroyObject(obj); }
            catch (Exception ex) { (failures ??= new List<Exception>()).Add(ex); }
        }

        /// <summary>
        /// 销毁对象。
        /// </summary>
        private void DestroyObject(T obj)
        {
            if (onDestroy != null)
            {
                onDestroy(obj);
            }
        }
    }
}
