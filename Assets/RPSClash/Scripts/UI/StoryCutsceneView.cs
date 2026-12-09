using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RPSClash.Data;
using RPSClash.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace RPSClash.UI
{
    /// <summary>
    /// Hierarchy-driven interactive comic-panel cutscene overlay for Story Mode.
    /// Every sequence page is a separate GameObject in the Hierarchy containing its own pre-assigned
    /// WebtoonPanels, characters, speech bubbles, and dialogue texts.
    /// </summary>
    public sealed class StoryCutsceneView : MonoBehaviour
    {
        [Serializable]
        public sealed class HierarchySequence
        {
            public string sequenceId;
            public List<GameObject> pageRoots = new List<GameObject>();
        }

        [Header("Main Menu Visual Reference (@2x)")]
        [SerializeField] private Sprite bgBackSprite;
        [SerializeField] private Sprite bgMidSprite;
        [SerializeField] private Sprite bgFrontSprite;
        [SerializeField] private Font uiFont;

        [Header("Webtoon Comic Panel Sprites")]
        [SerializeField] private Sprite topLeftMaskSprite;
        [SerializeField] private Sprite topLeftFrameSprite;
        [SerializeField] private Sprite topRightMaskSprite;
        [SerializeField] private Sprite topRightFrameSprite;
        [SerializeField] private Sprite bottomWideMaskSprite;
        [SerializeField] private Sprite bottomWideFrameSprite;
        [SerializeField] private Sprite splitTopMaskSprite;
        [SerializeField] private Sprite splitTopFrameSprite;
        [SerializeField] private Sprite splitBottomMaskSprite;
        [SerializeField] private Sprite splitBottomFrameSprite;
        [SerializeField] private Sprite speechBubbleSprite;

        [Header("Hierarchy Cutscene Pages")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private List<HierarchySequence> hierarchySequences = new List<HierarchySequence>();

        private Button _advanceButton;
        private Button _skipButton;
        private Text _hintText;
        private AudioManager _audioManager;

        private HierarchySequence _activeSequence;
        private int _pageIndex;
        private int _revealedCount;
        private readonly List<(RectTransform panelRect, GameObject contentRoot)> _activePagePanels = new List<(RectTransform, GameObject)>();
        private TaskCompletionSource<bool> _completionSource;
        private readonly List<Coroutine> _popRoutines = new List<Coroutine>();

        public bool IsPlaying => visualRoot != null && visualRoot.activeSelf;

        private void Awake()
        {
            BindHierarchyReferences();
            HideImmediate();
        }

        public async Awaitable PlaySequenceAsync(StorySequenceData sequence, CancellationToken ct)
        {
            if (sequence == null || string.IsNullOrEmpty(sequence.sequenceId))
            {
                return;
            }

            BindHierarchyReferences();
            HierarchySequence hSeq = FindHierarchySequence(sequence.sequenceId);
            if (hSeq == null || hSeq.pageRoots == null || hSeq.pageRoots.Count == 0)
            {
                return;
            }

            _activeSequence = hSeq;
            _pageIndex = 0;
            _revealedCount = 0;
            _completionSource = new TaskCompletionSource<bool>();

            if (_audioManager == null) _audioManager = FindFirstObjectByType<AudioManager>();

            visualRoot.SetActive(true);
            transform.SetAsLastSibling();
            OpenCurrentPageEmpty();

            using (ct.Register(() => _completionSource?.TrySetCanceled(ct)))
            {
                try
                {
                    await _completionSource.Task;
                }
                finally
                {
                    HideImmediate();
                }
            }
        }

        public void AdvanceNextStep()
        {
            if (_activeSequence == null || _completionSource == null || _completionSource.Task.IsCompleted)
            {
                return;
            }

            _audioManager?.PlayUiSelect();

            if (_revealedCount < _activePagePanels.Count)
            {
                RevealPanel(_revealedCount);
                _revealedCount++;
                UpdateHintLabel(_activePagePanels.Count);
                return;
            }

            _pageIndex++;
            if (_pageIndex < _activeSequence.pageRoots.Count)
            {
                _revealedCount = 0;
                OpenCurrentPageEmpty();
                return;
            }

            _completionSource?.TrySetResult(true);
        }

        public void SkipCutscene()
        {
            _audioManager?.PlayUiSelect();
            _completionSource?.TrySetResult(true);
        }

        public void HideImmediate()
        {
            StopPopRoutines();
            HideAllPageRoots();
            if (visualRoot != null) visualRoot.SetActive(false);
            _activeSequence = null;
        }

        private HierarchySequence FindHierarchySequence(string id)
        {
            for (int i = 0; i < hierarchySequences.Count; i++)
            {
                if (hierarchySequences[i] != null && string.Equals(hierarchySequences[i].sequenceId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return hierarchySequences[i];
                }
            }
            return null;
        }

        private void HideAllPageRoots()
        {
            for (int s = 0; s < hierarchySequences.Count; s++)
            {
                HierarchySequence seq = hierarchySequences[s];
                if (seq?.pageRoots == null) continue;
                for (int p = 0; p < seq.pageRoots.Count; p++)
                {
                    if (seq.pageRoots[p] != null) seq.pageRoots[p].SetActive(false);
                }
            }
        }

        private void OpenCurrentPageEmpty()
        {
            StopPopRoutines();
            HideAllPageRoots();
            _activePagePanels.Clear();

            GameObject pageRoot = _activeSequence.pageRoots[_pageIndex];
            if (pageRoot == null) return;
            pageRoot.SetActive(true);

            for (int i = 0; i < pageRoot.transform.childCount; i++)
            {
                Transform panelTr = pageRoot.transform.GetChild(i);
                Transform maskTr = panelTr.Find("PanelMask");
                Transform contentTr = maskTr != null ? maskTr.Find("Content") : null;
                if (contentTr != null)
                {
                    contentTr.gameObject.SetActive(false);
                    _activePagePanels.Add((panelTr as RectTransform, contentTr.gameObject));
                }
            }

            UpdateHintLabel(_activePagePanels.Count);
        }

        private void RevealPanel(int index)
        {
            if (index < 0 || index >= _activePagePanels.Count) return;
            (RectTransform rect, GameObject content) = _activePagePanels[index];
            if (content != null) content.SetActive(true);

            if (gameObject.activeInHierarchy && rect != null)
            {
                _popRoutines.Add(StartCoroutine(PopPanelRoutine(rect)));
            }
        }

        private void UpdateHintLabel(int totalPanels)
        {
            if (_hintText == null) return;
            if (_revealedCount < totalPanels)
            {
                _hintText.text = $"CLICK TO REVEAL PANEL ({_revealedCount}/{totalPanels})  ▶";
            }
            else if (_pageIndex < _activeSequence.pageRoots.Count - 1)
            {
                _hintText.text = "CLICK FOR NEXT PAGE  ▶▶";
            }
            else
            {
                _hintText.text = "CLICK TO CONTINUE  ▶▶";
            }
        }

        private IEnumerator PopPanelRoutine(RectTransform rect)
        {
            const float dur = 0.22f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                rect.localScale = Vector3.one * Mathf.Lerp(1.08f, 1f, ease);
                yield return null;
            }
            rect.localScale = Vector3.one;
        }

        private void StopPopRoutines()
        {
            for (int i = 0; i < _popRoutines.Count; i++)
            {
                if (_popRoutines[i] != null) StopCoroutine(_popRoutines[i]);
            }
            _popRoutines.Clear();
        }

        private void BindHierarchyReferences()
        {
            if (visualRoot == null)
            {
                Transform vr = transform.Find("VisualRoot");
                if (vr != null) visualRoot = vr.gameObject;
            }
            if (visualRoot == null) return;

            _advanceButton = visualRoot.GetComponent<Button>();
            if (_advanceButton != null)
            {
                _advanceButton.onClick.RemoveAllListeners();
                _advanceButton.onClick.AddListener(AdvanceNextStep);
            }

            Transform skTr = visualRoot.transform.Find("SkipButton");
            if (skTr != null)
            {
                _skipButton = skTr.GetComponent<Button>();
                if (_skipButton != null)
                {
                    _skipButton.onClick.RemoveAllListeners();
                    _skipButton.onClick.AddListener(SkipCutscene);
                }
            }

            Transform hTr = visualRoot.transform.Find("ClickHint");
            if (hTr != null) _hintText = hTr.GetComponent<Text>();
        }

        public void BakeAllSequencesIntoHierarchy(StoryCutsceneSO sourceData)
        {
            if (sourceData == null || sourceData.sequences == null) return;

            var rootRt = transform as RectTransform;
            if (rootRt != null)
            {
                rootRt.anchorMin = Vector2.zero;
                rootRt.anchorMax = Vector2.one;
                rootRt.offsetMin = Vector2.zero;
                rootRt.offsetMax = Vector2.zero;
            }

            Transform oldVr = transform.Find("VisualRoot");
            if (oldVr != null) DestroyImmediate(oldVr.gameObject);

            Font font = UiFontHelper.GetCustomFont(uiFont);

            visualRoot = new GameObject("VisualRoot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            visualRoot.transform.SetParent(transform, false);
            var vrRt = visualRoot.GetComponent<RectTransform>();
            vrRt.anchorMin = Vector2.zero;
            vrRt.anchorMax = Vector2.one;
            vrRt.offsetMin = Vector2.zero;
            vrRt.offsetMax = Vector2.zero;

            var bgImg = visualRoot.GetComponent<Image>();
            bgImg.sprite = bgBackSprite;
            bgImg.color = bgBackSprite != null ? Color.white : new Color(0.04f, 0.16f, 0.46f, 1f);

            visualRoot.GetComponent<Button>().transition = Selectable.Transition.None;

            CreateFullLayer("BG_Mid", visualRoot.transform, bgMidSprite);
            CreateFullLayer("BG_Front", visualRoot.transform, bgFrontSprite);

            var pagesRoot = new GameObject("Pages", typeof(RectTransform));
            pagesRoot.transform.SetParent(visualRoot.transform, false);
            var prRt = pagesRoot.GetComponent<RectTransform>();
            prRt.anchorMin = Vector2.zero;
            prRt.anchorMax = Vector2.one;
            prRt.offsetMin = Vector2.zero;
            prRt.offsetMax = Vector2.zero;

            hierarchySequences.Clear();
            foreach (StorySequenceData seq in sourceData.sequences)
            {
                if (seq == null || seq.pages == null) continue;
                var hSeq = new HierarchySequence { sequenceId = seq.sequenceId };
                for (int p = 0; p < seq.pages.Count; p++)
                {
                    StoryPageData page = seq.pages[p];
                    var pageObj = new GameObject($"{seq.sequenceId}_Page{p + 1}", typeof(RectTransform));
                    pageObj.transform.SetParent(pagesRoot.transform, false);
                    var pRt = pageObj.GetComponent<RectTransform>();
                    pRt.anchorMin = Vector2.zero;
                    pRt.anchorMax = Vector2.one;
                    pRt.offsetMin = Vector2.zero;
                    pRt.offsetMax = Vector2.zero;

                    int panelCount = page.panels != null ? page.panels.Count : 0;
                    for (int i = 0; i < panelCount; i++)
                    {
                        CreateBakedPanel(pageObj.transform, page.panels[i], i, panelCount, font);
                    }

                    pageObj.SetActive(false);
                    hSeq.pageRoots.Add(pageObj);
                }
                hierarchySequences.Add(hSeq);
            }

            CreateSkipAndHintChrome(visualRoot.transform, font);
            visualRoot.SetActive(false);
        }

        private void CreateBakedPanel(Transform parent, StoryPanelData data, int index, int total, Font font)
        {
            var outerObj = new GameObject($"WebtoonPanel_{index + 1}", typeof(RectTransform));
            outerObj.transform.SetParent(parent, false);
            var outerRt = outerObj.GetComponent<RectTransform>();
            outerRt.anchorMin = new Vector2(0.5f, 0.5f);
            outerRt.anchorMax = new Vector2(0.5f, 0.5f);
            outerRt.pivot = new Vector2(0.5f, 0.5f);

            Sprite mask, frame;
            Vector2 chMin, chMax, capMin, capMax;
            if (total <= 2)
            {
                outerRt.anchoredPosition = index == 0 ? new Vector2(0f, 222f) : new Vector2(0f, -208f);
                outerRt.sizeDelta = new Vector2(1700f, 420f);
                mask = index == 0 ? splitTopMaskSprite : splitBottomMaskSprite;
                frame = index == 0 ? splitTopFrameSprite : splitBottomFrameSprite;
                chMin = new Vector2(0.04f, 0.06f);
                chMax = new Vector2(0.32f, 0.94f);
                capMin = new Vector2(0.34f, 0.16f);
                capMax = new Vector2(0.94f, 0.78f);
            }
            else if (index == 0)
            {
                outerRt.anchoredPosition = new Vector2(-360f, 222f);
                outerRt.sizeDelta = new Vector2(1020f, 425f);
                mask = topLeftMaskSprite;
                frame = topLeftFrameSprite;
                chMin = new Vector2(0.03f, 0.06f);
                chMax = new Vector2(0.42f, 0.94f);
                capMin = new Vector2(0.42f, 0.14f);
                capMax = new Vector2(0.92f, 0.84f);
            }
            else if (index == 1)
            {
                outerRt.anchoredPosition = new Vector2(510f, 222f);
                outerRt.sizeDelta = new Vector2(680f, 425f);
                mask = topRightMaskSprite;
                frame = topRightFrameSprite;
                chMin = new Vector2(0.06f, 0.42f);
                chMax = new Vector2(0.94f, 0.94f);
                capMin = new Vector2(0.04f, 0.04f);
                capMax = new Vector2(0.96f, 0.44f);
            }
            else
            {
                outerRt.anchoredPosition = new Vector2(0f, -212f);
                outerRt.sizeDelta = new Vector2(1720f, 415f);
                mask = bottomWideMaskSprite;
                frame = bottomWideFrameSprite;
                chMin = new Vector2(0.04f, 0.06f);
                chMax = new Vector2(0.96f, 0.94f);
                capMin = new Vector2(0.48f, 0.14f);
                capMax = new Vector2(0.95f, 0.82f);
            }

            var maskObj = new GameObject("PanelMask", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
            maskObj.transform.SetParent(outerObj.transform, false);
            var maskRt = maskObj.GetComponent<RectTransform>();
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = Vector2.zero;
            maskRt.offsetMax = Vector2.zero;
            var maskImg = maskObj.GetComponent<Image>();
            maskImg.sprite = mask;
            maskImg.color = new Color(0.06f, 0.14f, 0.36f, 0.96f);
            maskImg.raycastTarget = false;
            maskObj.GetComponent<Mask>().showMaskGraphic = true;

            var contentObj = new GameObject("Content", typeof(RectTransform));
            contentObj.transform.SetParent(maskObj.transform, false);
            var contentRt = contentObj.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            var bdObj = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bdObj.transform.SetParent(contentObj.transform, false);
            var bdRt = bdObj.GetComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            var bdImg = bdObj.GetComponent<Image>();
            bdImg.sprite = data.backdropSprite;
            bdImg.color = data.backdropSprite != null ? Color.white : data.panelTint;
            bdImg.raycastTarget = false;

            bool hasLineup = data.characterLineup != null && data.characterLineup.Count > 0;
            bool hasCards = !hasLineup && data.extraCardSprites != null && data.extraCardSprites.Count > 0;

            if (hasLineup || hasCards)
            {
                var rowObj = new GameObject("LineupRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rowObj.transform.SetParent(contentObj.transform, false);
                var rowRt = rowObj.GetComponent<RectTransform>();
                rowRt.anchorMin = chMin;
                rowRt.anchorMax = chMax;
                rowRt.offsetMin = Vector2.zero;
                rowRt.offsetMax = Vector2.zero;
                var hlg = rowObj.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 14f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;

                int count = hasLineup ? data.characterLineup.Count : data.extraCardSprites.Count;
                for (int k = 0; k < count; k++)
                {
                    var itemObj = new GameObject($"Item_{k + 1}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    itemObj.transform.SetParent(rowObj.transform, false);
                    var img = itemObj.GetComponent<Image>();
                    img.sprite = hasLineup ? data.characterLineup[k].sprite : data.extraCardSprites[k];
                    img.color = hasLineup ? data.characterLineup[k].tint : Color.white;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                }
            }
            else if (data.characterSprite != null)
            {
                var chObj = new GameObject("Character", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                chObj.transform.SetParent(contentObj.transform, false);
                var chRt = chObj.GetComponent<RectTransform>();
                chRt.anchorMin = chMin;
                chRt.anchorMax = chMax;
                chRt.offsetMin = Vector2.zero;
                chRt.offsetMax = Vector2.zero;
                var chImg = chObj.GetComponent<Image>();
                chImg.sprite = data.characterSprite;
                chImg.preserveAspect = data.preserveAspect;
                chImg.raycastTarget = false;
            }

            if (!string.IsNullOrEmpty(data.dialogueText))
            {
                var capObj = new GameObject("CaptionBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                capObj.transform.SetParent(contentObj.transform, false);
                var capRt = capObj.GetComponent<RectTransform>();
                capRt.anchorMin = capMin;
                capRt.anchorMax = capMax;
                capRt.offsetMin = Vector2.zero;
                capRt.offsetMax = Vector2.zero;
                var capImg = capObj.GetComponent<Image>();
                capImg.enabled = !data.hideCaptionBox;
                if (!data.hideCaptionBox && speechBubbleSprite != null)
                {
                    capImg.sprite = speechBubbleSprite;
                    capImg.color = Color.white;
                }
                capImg.raycastTarget = false;

                bool hasSpeaker = !string.IsNullOrWhiteSpace(data.speakerName);
                bool usesComicBubble = !data.hideCaptionBox && speechBubbleSprite != null;
                if (hasSpeaker)
                {
                    var spkObj = new GameObject("Speaker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                    spkObj.transform.SetParent(capObj.transform, false);
                    var spkRt = spkObj.GetComponent<RectTransform>();
                    if (usesComicBubble)
                    {
                        spkRt.anchorMin = new Vector2(0.17f, 0.68f);
                        spkRt.anchorMax = new Vector2(0.92f, 0.93f);
                        spkRt.offsetMin = Vector2.zero;
                        spkRt.offsetMax = Vector2.zero;
                    }
                    else
                    {
                        spkRt.anchorMin = new Vector2(0f, 0.70f);
                        spkRt.anchorMax = new Vector2(1f, 1f);
                        spkRt.offsetMin = new Vector2(18f, 0f);
                        spkRt.offsetMax = new Vector2(-18f, -4f);
                    }
                    var spkTxt = spkObj.GetComponent<Text>();
                    spkTxt.font = font;
                    spkTxt.fontSize = 22;
                    spkTxt.fontStyle = FontStyle.BoldAndItalic;
                    spkTxt.color = usesComicBubble
                        ? new Color(0.84f, 0.12f, 0.46f, 1f)
                        : new Color(1f, 0.88f, 0.24f, 1f);
                    spkTxt.text = data.speakerName.ToUpperInvariant();
                    spkTxt.raycastTarget = false;
                }

                var dlgObj = new GameObject("Dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                dlgObj.transform.SetParent(capObj.transform, false);
                var dlgRt = dlgObj.GetComponent<RectTransform>();
                if (usesComicBubble)
                {
                    dlgRt.anchorMin = new Vector2(0.17f, 0.25f);
                    dlgRt.anchorMax = new Vector2(0.92f, hasSpeaker ? 0.68f : 0.90f);
                    dlgRt.offsetMin = Vector2.zero;
                    dlgRt.offsetMax = Vector2.zero;
                }
                else
                {
                    dlgRt.anchorMin = Vector2.zero;
                    dlgRt.anchorMax = new Vector2(1f, hasSpeaker ? 0.72f : 0.96f);
                    dlgRt.offsetMin = new Vector2(18f, 10f);
                    dlgRt.offsetMax = new Vector2(-18f, -4f);
                }

                var dlgTxt = dlgObj.GetComponent<Text>();
                dlgTxt.font = font;
                dlgTxt.fontSize = 22;
                dlgTxt.fontStyle = FontStyle.Bold;
                dlgTxt.alignment = TextAnchor.MiddleLeft;
                dlgTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                dlgTxt.verticalOverflow = VerticalWrapMode.Overflow;
                dlgTxt.text = data.dialogueText;
                dlgTxt.raycastTarget = false;
                if (!data.hideCaptionBox && speechBubbleSprite != null)
                {
                    dlgTxt.color = new Color(0.06f, 0.05f, 0.10f, 1f);
                }
                else
                {
                    dlgTxt.color = Color.white;
                    var ol = dlgObj.AddComponent<Outline>();
                    ol.effectColor = new Color(0.05f, 0.04f, 0.08f, 1f);
                    ol.effectDistance = new Vector2(2.5f, -2.5f);
                }
            }

            var frameObj = new GameObject("PanelFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frameObj.transform.SetParent(outerObj.transform, false);
            var frameRt = frameObj.GetComponent<RectTransform>();
            frameRt.anchorMin = Vector2.zero;
            frameRt.anchorMax = Vector2.one;
            frameRt.offsetMin = Vector2.zero;
            frameRt.offsetMax = Vector2.zero;
            var frameImg = frameObj.GetComponent<Image>();
            frameImg.sprite = frame;
            frameImg.color = Color.white;
            frameImg.raycastTarget = false;
        }

        private void CreateSkipAndHintChrome(Transform parent, Font font)
        {
            var skipObj = new GameObject("SkipButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            skipObj.transform.SetParent(parent, false);
            var skRt = skipObj.GetComponent<RectTransform>();
            skRt.anchorMin = new Vector2(1f, 1f);
            skRt.anchorMax = new Vector2(1f, 1f);
            skRt.pivot = new Vector2(1f, 1f);
            skRt.anchoredPosition = new Vector2(-36f, -28f);
            skRt.sizeDelta = new Vector2(168f, 64f);

            var skLblObj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            skLblObj.transform.SetParent(skipObj.transform, false);
            var skLblRt = skLblObj.GetComponent<RectTransform>();
            skLblRt.anchorMin = Vector2.zero;
            skLblRt.anchorMax = Vector2.one;
            skLblRt.offsetMin = Vector2.zero;
            skLblRt.offsetMax = Vector2.zero;
            var skTxt = skLblObj.GetComponent<Text>();
            skTxt.font = font;
            skTxt.fontSize = 26;
            skTxt.alignment = TextAnchor.MiddleCenter;
            skTxt.text = "SKIP ▶▶";

            UiFontHelper.StyleMainMenuButton(skipObj.GetComponent<Button>(), new Color(0.96f, 0.30f, 0.62f, 1f), 1.08f);

            var hintObj = new GameObject("ClickHint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            hintObj.transform.SetParent(parent, false);
            var hRt = hintObj.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0f);
            hRt.anchorMax = new Vector2(0.5f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, 22f);
            hRt.sizeDelta = new Vector2(760f, 52f);

            var hTxt = hintObj.GetComponent<Text>();
            hTxt.font = font;
            hTxt.fontSize = 26;
            hTxt.fontStyle = FontStyle.BoldAndItalic;
            hTxt.alignment = TextAnchor.MiddleCenter;
            hTxt.color = new Color(1f, 0.88f, 0.24f, 1f);
            hTxt.raycastTarget = false;
            var hOl = hintObj.AddComponent<Outline>();
            hOl.effectColor = new Color(0.05f, 0.04f, 0.08f, 1f);
            hOl.effectDistance = new Vector2(2.5f, -2.5f);

            Font jpFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 56) ?? font;
            var jojoObj = new GameObject("JojoMenacingGlyphs", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            jojoObj.transform.SetParent(parent, false);
            var jRt = jojoObj.GetComponent<RectTransform>();
            jRt.anchorMin = new Vector2(0f, 1f);
            jRt.anchorMax = new Vector2(0f, 1f);
            jRt.pivot = new Vector2(0f, 1f);
            jRt.anchoredPosition = new Vector2(36f, -18f);
            jRt.sizeDelta = new Vector2(320f, 90f);
            jRt.localRotation = Quaternion.Euler(0f, 0f, -6f);
            var jTxt = jojoObj.GetComponent<Text>();
            jTxt.font = jpFont;
            jTxt.fontSize = 46;
            jTxt.fontStyle = FontStyle.BoldAndItalic;
            jTxt.text = "ゴ ゴ ゴ";
            jTxt.color = new Color(0.96f, 0.30f, 0.62f, 0.92f);
            jTxt.raycastTarget = false;
            var jOl = jojoObj.AddComponent<Outline>();
            jOl.effectColor = new Color(1f, 0.88f, 0.24f, 1f);
            jOl.effectDistance = new Vector2(3f, -3f);
        }

        private static void CreateFullLayer(string name, Transform parent, Sprite sprite)
        {
            if (sprite == null) return;
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = obj.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = false;
            img.raycastTarget = false;
        }
    }
}
