using System.Collections.Generic;
using RPSClash.Domain.Models;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Classic Pokemon-style status plate used for Enemy (top-left) and Player (bottom-right).
    /// Displays name/tag, segmented HP bar (TargetWins or EliminationLosses),
    /// transparent Action Levels (R/P/S), and active Clash upgrade badges.
    /// </summary>
    public sealed class CombatantHudPlate : MonoBehaviour
    {
        [Header("Text Elements")]
        [SerializeField] private Text nameText;
        [SerializeField] private Text subtitleText;
        [SerializeField] private Text hpValueText;
        [SerializeField] private Text actionLevelsText;
        [SerializeField] private Text upgradesText;

        [Header("HP Bar")]
        [SerializeField] private Transform hpSegmentsContainer;
        [SerializeField] private Image plateBackground;

        private readonly List<Image> _hpSegments = new List<Image>();
        private int _maxHp;

        public void BindReferences(
            Text nameLbl,
            Text subtitleLbl,
            Text hpValLbl,
            Text actionLvlsLbl,
            Text upgradesLbl,
            Transform hpContainer,
            Image bg)
        {
            nameText = nameLbl;
            subtitleText = subtitleLbl;
            hpValueText = hpValLbl;
            actionLevelsText = actionLvlsLbl;
            upgradesText = upgradesLbl;
            hpSegmentsContainer = hpContainer;
            plateBackground = bg;
        }

        public void SetupCombatant(
            string displayName,
            string subtitle,
            int maxHp,
            int currentHp,
            ActionSet actions,
            ClashModifiers modifiers,
            Color accentColor)
        {
            _maxHp = Mathf.Max(1, maxHp);

            if (nameText != null) nameText.text = displayName.ToUpperInvariant();
            if (subtitleText != null)
            {
                subtitleText.text = subtitle;
                subtitleText.color = accentColor;
            }

            if (plateBackground != null)
            {
                plateBackground.color = new Color(0.11f, 0.13f, 0.19f, 0.94f);
            }

            RebuildHpSegments(_maxHp);
            UpdateHp(currentHp);
            UpdateActionAndUpgrades(actions, modifiers);
        }

        public void UpdateHp(int currentHp)
        {
            int clamped = Mathf.Clamp(currentHp, 0, _maxHp);
            float ratio = _maxHp > 0 ? (float)clamped / _maxHp : 0f;

            Color activeColor;
            if (ratio > 0.55f) activeColor = new Color(0.24f, 0.84f, 0.42f, 1f);
            else if (ratio > 0.28f) activeColor = new Color(0.95f, 0.75f, 0.18f, 1f);
            else activeColor = new Color(0.92f, 0.28f, 0.28f, 1f);

            Color emptyColor = new Color(0.18f, 0.21f, 0.27f, 1f);

            for (int i = 0; i < _hpSegments.Count; i++)
            {
                _hpSegments[i].color = i < clamped ? activeColor : emptyColor;
            }

            if (hpValueText != null)
            {
                hpValueText.text = $"HP {clamped}/{_maxHp}";
            }
        }

        public void UpdateActionAndUpgrades(ActionSet actions, ClashModifiers modifiers)
        {
            if (actionLevelsText != null && actions != null)
            {
                actionLevelsText.text = $"R Lv.{actions.RockLevel}  |  P Lv.{actions.PaperLevel}  |  S Lv.{actions.ScissorsLevel}";
            }

            if (upgradesText != null)
            {
                if (modifiers == null || modifiers.OwnedLabels.Count == 0)
                {
                    upgradesText.text = "Upgrades: None";
                    upgradesText.color = new Color(0.62f, 0.67f, 0.76f, 1f);
                }
                else
                {
                    upgradesText.text = "Upgrades: " + string.Join(", ", modifiers.OwnedLabels);
                    upgradesText.color = new Color(0.96f, 0.84f, 0.40f, 1f);
                }
            }
        }

        private void RebuildHpSegments(int count)
        {
            if (hpSegmentsContainer == null)
            {
                return;
            }

            for (int i = hpSegmentsContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = hpSegmentsContainer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }

            _hpSegments.Clear();

            for (int i = 0; i < count; i++)
            {
                var segObj = new GameObject($"HpSeg_{i}", typeof(RectTransform), typeof(Image));
                segObj.transform.SetParent(hpSegmentsContainer, false);
                var img = segObj.GetComponent<Image>();
                img.sprite = UiFontHelper.GetSolidSprite();
                img.color = new Color(0.24f, 0.84f, 0.42f, 1f);
                _hpSegments.Add(img);
            }
        }
    }
}
