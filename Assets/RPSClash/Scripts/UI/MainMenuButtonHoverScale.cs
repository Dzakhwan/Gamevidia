using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Smoothly scales up a Main Menu button on pointer hover and optionally shows a Star accent sprite.
    /// </summary>
    public sealed class MainMenuButtonHoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private float hoverScale = 1.09f;
        [SerializeField] private Sprite starSprite;
        [SerializeField] private bool starAtBottom;
        private bool _isHovered;
        private GameObject _hoverStarObj;

        public void SetHoverScale(float scale) => hoverScale = scale;
        public void SetStarSprite(Sprite sprite) => starSprite = sprite;
        public void SetStarBottom(bool atBottom) => starAtBottom = atBottom;

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            SetStarVisible(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            SetStarVisible(false);
        }

        private void OnDisable()
        {
            _isHovered = false;
            transform.localScale = Vector3.one;
            SetStarVisible(false);
        }

        private void SetStarVisible(bool visible)
        {
            if (starSprite == null) return;
            if (_hoverStarObj == null && visible)
            {
                _hoverStarObj = new GameObject("HoverStar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                _hoverStarObj.transform.SetParent(transform, false);
                var rect = _hoverStarObj.GetComponent<RectTransform>();
                rect.anchorMin = starAtBottom ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
                rect.anchorMax = starAtBottom ? new Vector2(0f, 0f) : new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = starAtBottom ? new Vector2(28f, 24f) : new Vector2(28f, -24f);
                rect.sizeDelta = new Vector2(56f, 56f);
                var img = _hoverStarObj.GetComponent<Image>();
                img.sprite = starSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            if (_hoverStarObj != null) _hoverStarObj.SetActive(visible);
        }

        private void Update()
        {
            Vector3 target = _isHovered ? Vector3.one * hoverScale : Vector3.one;
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        }
    }
}
