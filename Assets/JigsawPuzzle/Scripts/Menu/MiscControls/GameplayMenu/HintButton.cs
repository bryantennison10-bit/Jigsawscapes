using HootyBird.JigsawPuzzleEngine.Gameplay;
using HootyBird.JigsawPuzzleEngine.Services;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Hint system that auto-places correct pieces on the board.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class HintButton : MonoBehaviour
    {
        [SerializeField]
        private Puzzle puzzle;
        [SerializeField]
        private TMP_Text hintCountLabel;

        [SerializeField]
        [Tooltip("Number of pieces placed per hint use.")]
        private int piecesPerHint = 3;

        [SerializeField]
        [Tooltip("Starting hint count.")]
        private int startingHints = 5;

        [SerializeField]
        [Tooltip("Delay between each auto-placed piece for visual feedback.")]
        private float placementDelay = 0.3f;

        private int hintsRemaining;
        private Button button;
        private bool isPlacing;

        /// <summary>
        /// Fired for each piece auto-placed by hint, so PuzzleOverlay can track progress.
        /// </summary>
        public System.Action<PuzzlePiece> OnHintPiecePlaced { get; set; }
        public System.Action OnHintStarted { get; set; }
        public System.Action OnHintFinished { get; set; }

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
            hintsRemaining = startingHints;
            UpdateLabel();
        }

        private void OnClick()
        {
            if (isPlacing || hintsRemaining <= 0)
                return;

            if (puzzle == null || puzzle.PuzzlePieces == null)
                return;

            // Find unplaced pieces (not on board).
            List<PuzzlePiece> unplacedPieces = puzzle.PuzzlePieces
                .Where(p => p.State != PuzzlePieceState.Board)
                .OrderBy(_ => Random.value)
                .Take(piecesPerHint)
                .ToList();

            if (unplacedPieces.Count == 0)
                return;

            AudioService.Instance.PlaySfx("menu-click", .4f);

            hintsRemaining--;
            UpdateLabel();

            StartCoroutine(PlacePiecesRoutine(unplacedPieces));
        }

        private IEnumerator PlacePiecesRoutine(List<PuzzlePiece> pieces)
        {
            isPlacing = true;
            OnHintStarted?.Invoke();

            foreach (PuzzlePiece piece in pieces)
            {
                // Clear cluster if part of one.
                if (piece.Cluster != null)
                {
                    puzzle.ClearCluster(piece.Cluster);
                }

                // Remember start position (in panel) before reparenting.
                Vector3 startWorldPos = piece.transform.position;

                // Reparent from panel to puzzle board so layout group doesn't override position.
                piece.transform.SetParent(puzzle.RectTransform, true);
                piece.transform.localScale = Vector3.one;

                // Reset rotation to Up (use SaveFile origin to avoid triggering player feedback).
                piece.RotateTo(PuzzlePieceDirection.Up, true, PuzzlePieceEventOrigin.SaveFile);

                // Snap to board to calculate target position.
                piece.SnapToBoard(PuzzlePieceEventOrigin.SaveFile);
                Vector3 targetWorldPos = piece.transform.position;

                // Animate: fly from panel to board position.
                yield return SmoothMove(piece.transform, startWorldPos, targetWorldPos, 0.4f);

                // Notify listeners.
                OnHintPiecePlaced?.Invoke(piece);

                AudioService.Instance.PlaySfx("puzzle-piece-connected", .4f);

                yield return new WaitForSeconds(placementDelay * 0.3f);
            }

            isPlacing = false;
            OnHintFinished?.Invoke();
        }

        private IEnumerator SmoothMove(Transform t, Vector3 from, Vector3 to, float duration)
        {
            float elapsed = 0f;
            t.position = from;
            // Start small, pop to full at arrival.
            Vector3 originalScale = t.localScale;
            t.localScale = originalScale * 0.6f;

            while (elapsed < duration)
            {
                if (t == null) yield break;
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / duration);

                // Ease out cubic for smooth deceleration.
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                t.position = Vector3.Lerp(from, to, ease);

                // Scale: grow from 0.6 → 1.1 → 1.0.
                float scale;
                if (p < 0.8f)
                    scale = Mathf.Lerp(0.6f, 1.1f, p / 0.8f);
                else
                    scale = Mathf.Lerp(1.1f, 1f, (p - 0.8f) / 0.2f);
                t.localScale = originalScale * scale;

                yield return null;
            }

            if (t != null)
            {
                t.position = to;
                t.localScale = originalScale;
            }
        }

        /// <summary>
        /// Add hints (e.g., from rewarded ad).
        /// </summary>
        public void AddHints(int count)
        {
            hintsRemaining += count;
            UpdateLabel();
        }

        /// <summary>
        /// Reset hints to starting value.
        /// </summary>
        public void ResetHints()
        {
            hintsRemaining = startingHints;
            UpdateLabel();
        }

        private void UpdateLabel()
        {
            if (hintCountLabel != null)
            {
                hintCountLabel.text = hintsRemaining.ToString();
            }

            if (button != null)
            {
                button.interactable = hintsRemaining > 0;
            }
        }
    }
}
