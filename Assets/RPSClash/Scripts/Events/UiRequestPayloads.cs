using System;
using System.Collections.Generic;
using RPSClash.Data;
using RPSClash.Domain.Logic;
using RPSClash.Domain.Models;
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

    /// <summary>One card type on the level-up review screen.</summary>
    [Serializable]
    public struct LevelUpEntry
    {
        public CardTypeKey Card;
        public int PreviousLevel;
        public int Level;
        public bool PlayedThisStage;

        public LevelUpEntry(CardTypeKey card, int previousLevel, int level, bool playedThisStage)
        {
            Card = card;
            PreviousLevel = previousLevel;
            Level = level;
            PlayedThisStage = playedThisStage;
        }

        public bool LeveledUp => Level > PreviousLevel;
        public bool IsMaxLevel => Level >= CardProgression.MaxLevel;
    }

    /// <summary>
    /// System -> UI request to review which card types levelled up after a cleared stage.
    /// </summary>
    [Serializable]
    public struct LevelUpReviewPayload
    {
        public int CompletedStageNumber;
        public IReadOnlyList<LevelUpEntry> Cards;

        public LevelUpReviewPayload(int completedStageNumber, IReadOnlyList<LevelUpEntry> cards)
        {
            CompletedStageNumber = completedStageNumber;
            Cards = cards;
        }
    }

    /// <summary>
    /// System -> UI request to show the stage payout breakdown before it is cashed out.
    /// </summary>
    [Serializable]
    public struct PaymentPayload
    {
        public int CompletedStageNumber;
        public int RemainingHp;
        public int BalanceBefore;
        public int InterestStep;
        public StagePayout Payout;

        public PaymentPayload(int completedStageNumber, int remainingHp, int balanceBefore, int interestStep, StagePayout payout)
        {
            CompletedStageNumber = completedStageNumber;
            RemainingHp = remainingHp;
            BalanceBefore = balanceBefore;
            InterestStep = interestStep;
            Payout = payout;
        }
    }

    /// <summary>One ability for sale in the between-stage shop.</summary>
    [Serializable]
    public struct ShopOfferEntry
    {
        public UpgradeDefinitionSO Ability;
        public int Price;
        public bool Affordable;
        public bool Purchased;

        public ShopOfferEntry(UpgradeDefinitionSO ability, int price, bool affordable, bool purchased)
        {
            Ability = ability;
            Price = price;
            Affordable = affordable;
            Purchased = purchased;
        }
    }

    /// <summary>
    /// System -> UI request to show (or refresh) the ability shop.
    /// </summary>
    [Serializable]
    public struct ShopPayload
    {
        public int NextStageNumber;
        public int Balance;
        public IReadOnlyList<ShopOfferEntry> Offers;

        public ShopPayload(int nextStageNumber, int balance, IReadOnlyList<ShopOfferEntry> offers)
        {
            NextStageNumber = nextStageNumber;
            Balance = balance;
            Offers = offers;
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
