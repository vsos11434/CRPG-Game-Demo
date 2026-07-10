using System;
using Unity.Collections;
using UnityEngine;

public class AIBattleStatePool : MonoBehaviour
{
    public static AIBattleStatePool Instance;

    [Header("宇宙容量")]
    public int poolSize = 50000;

    private BattleState[] _pool;
    private int _cursor = 0;

    private void Awake()
    {
        Instance = this;
        _pool = new BattleState[poolSize];

        Debug.Log($"<color=cyan>[预分配]</color> 正在向系统申请 {poolSize} 个平行宇宙的内存...");

        for (int i = 0; i < poolSize; i++)
        {
            _pool[i] = new BattleState();
            _pool[i].Allocate(Allocator.Persistent);
        }
        Debug.Log($"<color=cyan>[预分配完成]</color> 内存池准备就绪！");
    }

    public void ResetArena()
    {
        _cursor = 0;
    }

    public BattleState RentShell()
    {
        if (_cursor >= poolSize)
        {
            throw new Exception("内存池已耗尽！请增加 poolSize！");
        }

        BattleState shell = _pool[_cursor++];
        shell.OnRecycle(); return shell;
    }

    private void OnDestroy()
    {
        if (_pool != null)
        {
            for (int i = 0; i < poolSize; i++)
            {
                _pool[i].Dispose();
            }
        }
    }
}