using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Data
{
    [CreateAssetMenu(fileName = "CharacterEmotSet", menuName = "RPS Clash/Character Emot Set")]
    public sealed class CharacterEmotSetSO : ScriptableObject
    {
        [Header("Expression Emot Sprites")]
        public Sprite idleEmot;
        public Sprite confidentEmot;
        public Sprite happyEmot;
        public Sprite laughEmot;
        public Sprite angryEmot;
        public Sprite surprisedEmot;
        public Sprite defeatedEmot;

        public Sprite GetEmot(NpcExpression expression)
        {
            Sprite primary = expression switch
            {
                NpcExpression.Confident => confidentEmot != null ? confidentEmot : happyEmot,
                NpcExpression.Happy => happyEmot,
                NpcExpression.Laugh => laughEmot != null ? laughEmot : happyEmot,
                NpcExpression.Angry => angryEmot,
                NpcExpression.Surprised => surprisedEmot != null ? surprisedEmot : angryEmot,
                NpcExpression.Defeated => defeatedEmot != null ? defeatedEmot : surprisedEmot,
                _ => idleEmot
            };

            if (primary != null) return primary;
            return idleEmot != null ? idleEmot : happyEmot;
        }
    }
}
