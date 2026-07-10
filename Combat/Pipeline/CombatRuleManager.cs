using UnityEngine;

public class CombatRuleManager : MonoBehaviour
{
    private CoreRuleInterceptor coreRuleInterceptor;

    private void Awake()
    {
        coreRuleInterceptor = new CoreRuleInterceptor();
    }

    private void OnEnable()
    {
        CombatEvent.OnDamageIntentBroadcast += coreRuleInterceptor.OnDamageIntercept;
    }

    private void OnDisable()
    {
        CombatEvent.OnDamageIntentBroadcast -= coreRuleInterceptor.OnDamageIntercept;
    }
}