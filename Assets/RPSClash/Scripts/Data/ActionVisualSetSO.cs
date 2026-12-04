using RPSClash.Domain.Models;
using UnityEngine;

namespace RPSClash.Data
{
    [CreateAssetMenu(fileName = "ActionVisualSet", menuName = "RPS Clash/Action Visual Set")]
    public sealed class ActionVisualSetSO : ScriptableObject
    {
        [Header("Rock Sprites (Lv.1 - Lv.3)")]
        public Sprite rockLv1;
        public Sprite rockLv2;
        public Sprite rockLv3;

        [Header("Paper Sprites (Lv.1 - Lv.3)")]
        public Sprite paperLv1;
        public Sprite paperLv2;
        public Sprite paperLv3;

        [Header("Scissors Sprites (Lv.1 - Lv.3)")]
        public Sprite scissorsLv1;
        public Sprite scissorsLv2;
        public Sprite scissorsLv3;

        [Header("Level Evolution Colors")]
        public Color lv1FrameColor = new Color(0.24f, 0.27f, 0.34f, 1f);
        public Color lv2FrameColor = new Color(0.18f, 0.56f, 0.88f, 1f);
        public Color lv3FrameColor = new Color(0.95f, 0.68f, 0.16f, 1f);

        public Sprite GetSprite(ActionType action, int level)
        {
            return action switch
            {
                ActionType.Rock => PickLevel(rockLv1, rockLv2, rockLv3, level),
                ActionType.Paper => PickLevel(paperLv1, paperLv2, paperLv3, level),
                ActionType.Scissors => PickLevel(scissorsLv1, scissorsLv2, scissorsLv3, level),
                _ => null
            };
        }

        public Color GetFrameColor(int level)
        {
            if (level >= 3) return lv3FrameColor;
            if (level == 2) return lv2FrameColor;
            return lv1FrameColor;
        }

        private static Sprite PickLevel(Sprite lv1, Sprite lv2, Sprite lv3, int level)
        {
            if (level >= 3 && lv3 != null) return lv3;
            if (level >= 2 && lv2 != null) return lv2;
            return lv1;
        }
    }
}
