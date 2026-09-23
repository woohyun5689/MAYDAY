using UnityEngine;
namespace Mayday
{
    [CreateAssetMenu(menuName="Mayday/Prototype Balance")]
    public class MaydayBalance : ScriptableObject
    {
        public string profile="EXPERIMENTAL 0.1 — 사용자 승인 시험안";
        public float fuelBaseLitersPerSecond=.04f;
        public float fuelThrottleLitersPerSecond=.10f;
        public float leakLitersPerSecond=.12f;
        public float assistRechargeCap=7;
        public float hungerPerMinute=1.6f;
        public float thirstPerMinute=2.4f;
        public float flareDamage=35;
        public float enemyDamage=8;
        public float enemyAttackInterval=1.5f;
    }
}
