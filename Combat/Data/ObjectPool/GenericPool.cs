using System.Collections.Generic;
using UnityEngine;

public static class GenericPool<T> where T : class, IPoolable, new()
{
    private static readonly Stack<T> _pool = new Stack<T>(32);

    public static T Get()
    {
        T obj;
        if (_pool.Count > 0)
        {
            obj = _pool.Pop();
        }
        else
        {
            obj = new T();
        }

        obj.OnSpawn();
        return obj;
    }

    public static void Release(T obj)
    {
        if (obj == null) return;

#if UNITY_EDITOR
        if (_pool.Contains(obj))
        {
            Debug.LogError($"<color=red>[对象池错误]</color> 尝试归还一个已经在池子里的对象！类型: {typeof(T).Name}");
            return;
        }
#endif

        obj.OnRecycle();

        _pool.Push(obj);
    }
}