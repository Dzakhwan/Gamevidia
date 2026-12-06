using RPSClash.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Between-stage screen 2/3: the stage payout breakdown (base, remaining HP, interest) and CASH OUT.
    /// </summary>
    public sealed class PaymentView : MonoBehaviour
    {
        [SerializeField] private UnityEvent onCashOutClicked = new UnityEvent();
        [SerializeField] private Text headerText;
        [SerializeField] private Text balanceText;
        [SerializeField] private Text baseValueText;
        [SerializeField] private Text hpLabelText;
        [SerializeField] private Text hpValueText;
        [SerializeField] private Text interestLabelText;
        [SerializeField] private Text interestValueText;
        [SerializeField] private Text totalValueText;
        [SerializeField] private Button cashOutButton;
        [SerializeField] private Image panelBackgroundImage;
        [SerializeField] private Sprite bluePanelSprite;

        public UnityEvent OnCashOutClicked => onCashOutClicked;

        private void Awake()
        {
            if (cashOutButton != null)
            {
                cashOutButton.onClick.RemoveAllListeners();
                cashOutButton.onClick.AddListener(() => onCashOutClicked?.Invoke());
            }
        }

        public void Show(PaymentPayload payload)
        {
            int interestStep = payload.InterestStep;
            gameObject.SetActive(true);
            ApplyPaymentTheme();

            if (headerText != null) headerText.text = "$ PAYMENT";
            if (balanceText != null) balanceText.text = $"SAVED  ${payload.BalanceBefore}";
            if (baseValueText != null) baseValueText.text = $"${payload.Payout.Base}";
            if (hpLabelText != null) hpLabelText.text = $"HP LEFT (x{payload.RemainingHp})";
            if (hpValueText != null) hpValueText.text = $"${payload.Payout.HpBonus}";
            if (interestLabelText != null) interestLabelText.text = $"INTEREST PER ${interestStep}";
            if (interestValueText != null) interestValueText.text = $"${payload.Payout.Interest}";
            if (totalValueText != null) totalValueText.text = $"${payload.Payout.Total}";
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void ApplyPaymentTheme()
        {
            if (panelBackgroundImage != null && bluePanelSprite != null)
            {
                panelBackgroundImage.sprite = bluePanelSprite;
                panelBackgroundImage.type = Image.Type.Simple;
                panelBackgroundImage.preserveAspect = false;
                panelBackgroundImage.color = Color.white;
            }

            if (cashOutButton != null)
            {
                Image btnImg = cashOutButton.GetComponent<Image>();
                if (btnImg != null)
                {
                    Sprite grad = UiFontHelper.GetMintCyanGradientSprite();
                    btnImg.sprite = grad;
                    btnImg.type = grad != null && grad.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                    btnImg.color = Color.white;
                }
            }
        }
    }
}
