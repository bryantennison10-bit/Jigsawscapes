using UnityEngine;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Placeholder for banner ad at the bottom of gameplay screen.
    /// Replace with actual AdMob integration later.
    /// </summary>
    public class AdBannerPlaceholder : MonoBehaviour
    {
        [SerializeField]
        private Image placeholderImage;
        [SerializeField]
        private TMPro.TMP_Text placeholderText;

        private RectTransform rectTransform;

        /// <summary>
        /// Standard mobile banner height in dp.
        /// </summary>
        private const float BANNER_HEIGHT_DP = 50f;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            SetupPlaceholder();
        }

        private void SetupPlaceholder()
        {
            if (placeholderText != null)
            {
                placeholderText.text = "Ad Space";
            }
        }

        /// <summary>
        /// Call this when real ad is loaded to hide placeholder.
        /// </summary>
        public void OnAdLoaded()
        {
            if (placeholderImage != null)
                placeholderImage.enabled = false;
            if (placeholderText != null)
                placeholderText.enabled = false;
        }

        /// <summary>
        /// Call this when ad fails to load.
        /// </summary>
        public void OnAdFailed()
        {
            if (placeholderImage != null)
                placeholderImage.enabled = true;
            if (placeholderText != null)
                placeholderText.enabled = true;
        }

        /// <summary>
        /// Show/hide the banner space.
        /// </summary>
        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }
    }
}
