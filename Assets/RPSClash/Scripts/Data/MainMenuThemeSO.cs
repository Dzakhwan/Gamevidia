using UnityEngine;

namespace RPSClash.Data
{
    /// <summary>
    /// ScriptableObject holding all visual and audio assets for the standalone MainMenu scene.
    /// Drop custom sprites/audio clips here or place them in Assets/RPSClash/Art/MainMenu
    /// and Assets/RPSClash/Audio/MainMenu for automatic assignment via RPS Clash setup.
    /// </summary>
    [CreateAssetMenu(fileName = "MainMenuTheme", menuName = "RPS Clash/Main Menu Theme")]
    public sealed class MainMenuThemeSO : ScriptableObject
    {
        [Header("Background")]
        public Sprite backgroundSprite;
        public Color backgroundColor = new Color(0.08f, 0.11f, 0.17f, 1f);

        [Header("Title & Logo")]
        public Sprite titleLogoSprite;
        public string gameTitle = "RPS CLASH";
        public string tagline = "Three choices. One winner. No mercy.";
        public Color titleColor = new Color(1f, 0.85f, 0.25f, 1f);
        public Color taglineColor = new Color(0.78f, 0.84f, 0.94f, 1f);

        [Header("Buttons")]
        public Sprite playButtonSprite;
        public Color playButtonColor = new Color(0.22f, 0.68f, 0.42f, 1f);
        public Sprite muteButtonSprite;
        public Color muteButtonColor = new Color(0.24f, 0.36f, 0.52f, 1f);
        public Sprite exitButtonSprite;
        public Color exitButtonColor = new Color(0.55f, 0.24f, 0.26f, 1f);

        [Header("Audio")]
        public AudioClip menuBgm;
        public AudioClip uiSelectClip;
        public AudioClip uiHoverClip;
    }
}
