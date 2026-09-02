using HootyBird.JigsawPuzzleEngine.Services;
using UnityEngine;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Cycles puzzle board background color through preset colors.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class BoardBackgroundCycler : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("The board background Image component.")]
        private Image boardBackground;

        [SerializeField]
        [Tooltip("Preset background colors to cycle through.")]
        private Color[] presetColors = new Color[]
        {
            new Color(0.85f, 0.85f, 0.85f, 1f), // Light gray (default)
            new Color(0.95f, 0.95f, 0.90f, 1f), // Warm white
            new Color(0.75f, 0.85f, 0.75f, 1f), // Soft green
            new Color(0.75f, 0.80f, 0.90f, 1f), // Soft blue
            new Color(0.90f, 0.80f, 0.75f, 1f), // Soft orange
            new Color(0.20f, 0.20f, 0.20f, 1f), // Dark
        };

        private int currentColorIndex;
        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
            currentColorIndex = 0;
        }

        private void OnClick()
        {
            if (boardBackground == null || presetColors.Length == 0)
                return;

            AudioService.Instance.PlaySfx("menu-click", .4f);

            currentColorIndex = (currentColorIndex + 1) % presetColors.Length;
            boardBackground.color = presetColors[currentColorIndex];
        }

        /// <summary>
        /// Reset to default color (first preset).
        /// </summary>
        public void ResetColor()
        {
            currentColorIndex = 0;
            if (boardBackground != null && presetColors.Length > 0)
            {
                boardBackground.color = presetColors[0];
            }
        }
    }
}
