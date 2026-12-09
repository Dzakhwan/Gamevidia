using System;
using System.Collections.Generic;
using UnityEngine;

namespace RPSClash.Data
{
    [Serializable]
    public sealed class StoryLineupEntry
    {
        public Sprite sprite;
        public Color tint = Color.white;
    }

    [Serializable]
    public sealed class StoryPanelData
    {
        public Sprite backdropSprite;
        public Sprite characterSprite;
        public List<Sprite> extraCardSprites = new List<Sprite>();
        public List<StoryLineupEntry> characterLineup = new List<StoryLineupEntry>();
        public Color panelTint = new Color(0.06f, 0.24f, 0.62f, 1f);
        public string speakerName;
        [TextArea(2, 4)] public string dialogueText;
        public bool hideCaptionBox;
        public bool preserveAspect = true;
    }

    [Serializable]
    public sealed class StoryPageData
    {
        public List<StoryPanelData> panels = new List<StoryPanelData>();
    }

    [Serializable]
    public sealed class StorySequenceData
    {
        public string sequenceId;
        public List<StoryPageData> pages = new List<StoryPageData>();
    }

    /// <summary>
    /// Holds all Story Mode comic-panel cutscene sequences adapted from Story.txt.
    /// </summary>
    [CreateAssetMenu(menuName = "RPS Clash/Story Cutscene Data", fileName = "StoryCutscenes")]
    public sealed class StoryCutsceneSO : ScriptableObject
    {
        public List<StorySequenceData> sequences = new List<StorySequenceData>();

        public StorySequenceData GetSequence(string sequenceId)
        {
            if (string.IsNullOrEmpty(sequenceId) || sequences == null) return null;
            for (int i = 0; i < sequences.Count; i++)
            {
                if (sequences[i] != null && string.Equals(sequences[i].sequenceId, sequenceId, StringComparison.OrdinalIgnoreCase))
                {
                    return sequences[i];
                }
            }
            return null;
        }

        public StorySequenceData GetSequenceForStage(int stageIndex)
        {
            return stageIndex switch
            {
                0 => GetSequence("prologue"),
                1 => GetSequence("pre_stage_2"),
                2 => GetSequence("pre_stage_3"),
                3 => GetSequence("pre_stage_4"),
                _ => null
            };
        }
    }
}
