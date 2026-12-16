using RealityStrike.Domain;
using UnityEngine;

namespace RealityStrike.Gameplay
{
    [CreateAssetMenu(menuName = "Reality Strike/Training configuration")]
    public sealed class TrainingConfig : ScriptableObject
    {
        [SerializeField] TrainingRules rules = new TrainingRules();
        [SerializeField, Min(0.1f)] float targetLifetime = 6f;

        public TrainingRules Rules => rules;
        public float TargetLifetime => targetLifetime;
    }
}
