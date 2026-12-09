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

        private GameObject _dimmerObj;

        private void ApplyPaymentTheme()
        {
            if (transform is RectTransform rt)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(680f, 740f);
            }

            if (_dimmerObj == null && transform.parent != null)
            {
                _dimmerObj = new GameObject("PaymentDimmer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _dimmerObj.transform.SetParent(transform.parent, false);
                _dimmerObj.transform.SetSiblingIndex(transform.GetSiblingIndex());
                var dRt = _dimmerObj.GetComponent<RectTransform>();
                dRt.anchorMin = Vector2.zero;
                dRt.anchorMax = Vector2.one;
                dRt.offsetMin = Vector2.zero;
                dRt.offsetMax = Vector2.zero;
                var dImg = _dimmerObj.GetComponent<Image>();
                dImg.color = new Color(0.03f, 0.08f, 0.22f, 0.65f);
            }
            if (_dimmerObj != null) _dimmerObj.SetActive(true);

            Image bg = panelBackgroundImage != null ? panelBackgroundImage : GetComponent<Image>();
            if (bg != null)
            {
                Sprite panelSprite = bluePanelSprite != null ? bluePanelSprite : UiFontHelper.GetRoyalBluePanelSprite();
                bg.sprite = panelSprite;
                bg.type = panelSprite != null && panelSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                bg.preserveAspect = false;
                bg.color = Color.white;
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
                var scaler = cashOutButton.GetComponent<MainMenuButtonHoverScale>() ?? cashOutButton.gameObject.AddComponent<MainMenuButtonHoverScale>();
                scaler.SetHoverScale(1.06f);
            }
        }

        private void OnDisable()
        {
            if (_dimmerObj != null) _dimmerObj.SetActive(false);
        }
    }
}
