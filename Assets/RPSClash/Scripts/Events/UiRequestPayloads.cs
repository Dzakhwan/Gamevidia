using System;
using System.Collections.Generic;
using RPSClash.Data;
using UnityEngine;

namespace RPSClash.Events
{
    /// <summary>
    /// System -> UI request to open the Rock/Paper/Scissors picker (Wildcard / Lockdown).
    /// </summary>
    [Serializable]
    public struct ActionChoiceRequestPayload
    {
        public string Title;

        public ActionChoiceRequestPayload(string title)
        {
            Title = title;
        }
    }

    /// <summary>
    /// System -> UI request to present the post-stage upgrade draft.
    /// </summary>
    [Serializable]
    public struct UpgradeChoicesPayload
    {
        public int CompletedStageNumber;
        public IReadOnlyList<UpgradeDefinitionSO> Choices;

        public UpgradeChoicesPayload(int completedStageNumber, IReadOnlyList<UpgradeDefinitionSO> choices)
        {
            CompletedStageNumber = completedStageNumber;
            Choices = choices;
        }
    }

    /// <summary>
    /// System -> UI request to show the end-of-run result screen.
    /// </summary>
    [Serializable]
    public struct ResultScreenPayload
    {
        public string Title;
        public string Summary;
        public Color TitleColor;
        public string PrimaryLabel;
        public bool ShowMainMenuButton;

        public ResultScreenPayload(string title, string summary, Color titleColor, string primaryLabel, bool showMainMenuButton = true)
        {
            Title = title;
            Summary = summary;
            TitleColor = titleColor;
            PrimaryLabel = primaryLabel;
            ShowMainMenuButton = showMainMenuButton;
        }
    }
}
