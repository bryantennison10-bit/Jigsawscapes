using TMPro;
using UnityEngine;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Tracks and displays points earned by correctly placing puzzle pieces.
    /// </summary>
    public class PointsCounter : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text pointsLabel;

        [SerializeField]
        [Tooltip("Points awarded per correctly placed piece.")]
        private int pointsPerPiece = 10;

        [SerializeField]
        [Tooltip("Bonus multiplier for consecutive placements.")]
        private int comboBonus = 5;

        private int currentPoints;
        private int comboCount;

        public int CurrentPoints => currentPoints;

        private void Awake()
        {
            ResetPoints();
        }

        /// <summary>
        /// Called when a piece is correctly snapped to the board.
        /// </summary>
        public void OnPieceCorrectlyPlaced()
        {
            comboCount++;
            int earned = pointsPerPiece + (comboCount > 1 ? comboBonus * (comboCount - 1) : 0);
            currentPoints += earned;
            UpdateLabel();
        }

        /// <summary>
        /// Call when player fails or combo breaks (e.g., piece returned to tray).
        /// </summary>
        public void ResetCombo()
        {
            comboCount = 0;
        }

        /// <summary>
        /// Reset all points (new puzzle).
        /// </summary>
        public void ResetPoints()
        {
            currentPoints = 0;
            comboCount = 0;
            UpdateLabel();
        }

        private void UpdateLabel()
        {
            if (pointsLabel != null)
            {
                pointsLabel.text = currentPoints.ToString();
            }
        }
    }
}
