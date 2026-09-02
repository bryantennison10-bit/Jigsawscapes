using HootyBird.JigsawPuzzleEngine.Services;
using UnityEngine;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Full reference image popup. Shows the complete puzzle image.
    /// </summary>
    public class ReferenceImagePopup : MonoBehaviour
    {
        [SerializeField]
        private RawImage referenceImage;
        [SerializeField]
        private Button closeButton;
        [SerializeField]
        private Button backgroundOverlay;
        [SerializeField]
        private CanvasGroup canvasGroup;

        private void Awake()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(Hide);

            if (backgroundOverlay != null)
                backgroundOverlay.onClick.AddListener(Hide);

            // Start hidden.
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Show the popup with the puzzle image.
        /// </summary>
        public void Show(Texture puzzleTexture, Rect uvRect)
        {
            if (referenceImage == null)
                return;

            referenceImage.texture = puzzleTexture;
            referenceImage.uvRect = uvRect;

            // Adjust aspect ratio.
            float textureAspect = (float)puzzleTexture.width / puzzleTexture.height;
            AspectRatioFitter fitter = referenceImage.GetComponent<AspectRatioFitter>();
            if (fitter != null)
            {
                fitter.aspectRatio = textureAspect * (uvRect.width / uvRect.height);
            }

            gameObject.SetActive(true);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }

            AudioService.Instance.PlaySfx("menu-click", .4f);
        }

        /// <summary>
        /// Hide the popup.
        /// </summary>
        public void Hide()
        {
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }

            gameObject.SetActive(false);
            AudioService.Instance.PlaySfx("menu-back", .4f);
        }
    }
}
