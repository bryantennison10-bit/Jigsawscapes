using HootyBird.JigsawPuzzleEngine.Gameplay;
using HootyBird.JigsawPuzzleEngine.Services;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Sends all wrongly placed pieces (Overlay state, not snapped to board) back to bottom panel.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class BrushButton : MonoBehaviour
    {
        [SerializeField]
        private Puzzle puzzle;
        [SerializeField]
        private PuzzlePiecesPanel puzzlePiecesPanel;

        [SerializeField]
        [Tooltip("Duration for each piece fly animation.")]
        private float flyDuration = 0.35f;

        [SerializeField]
        [Tooltip("Stagger delay between each piece starting to fly.")]
        private float staggerDelay = 0.05f;

        private Button button;
        private bool isSweeping;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            if (isSweeping)
                return;
            if (puzzle == null || puzzle.PuzzlePieces == null || puzzle.PuzzlePieces.Count == 0)
                return;

            // Collect all pieces that are on the overlay (dragged to board area but not snapped).
            List<PuzzlePiece> overlayPieces = puzzle.PuzzlePieces
                .Where(p => p.State == PuzzlePieceState.Overlay)
                .ToList();

            if (overlayPieces.Count == 0)
                return;

            AudioService.Instance.PlaySfx("menu-click", .4f);

            StartCoroutine(SweepRoutine(overlayPieces));
        }

        private IEnumerator SweepRoutine(List<PuzzlePiece> overlayPieces)
        {
            isSweeping = true;

            // Clear clusters first.
            foreach (PuzzlePiece piece in overlayPieces)
            {
                if (piece.Cluster != null)
                    puzzle.ClearCluster(piece.Cluster);
            }

            // Target: center of the pieces panel.
            Vector3 panelCenter = puzzlePiecesPanel.RectTransform.position;

            // Stagger-launch all pieces toward the panel simultaneously.
            int remaining = overlayPieces.Count;
            foreach (PuzzlePiece piece in overlayPieces)
            {
                StartCoroutine(FlyToPanel(piece, panelCenter, flyDuration, () => remaining--));
                yield return new WaitForSeconds(staggerDelay);
            }

            // Wait for all to finish.
            while (remaining > 0)
                yield return null;

            // Re-initialize bottom panel with all unplaced pieces.
            List<PuzzlePiece> unplacedPieces = puzzle.PuzzlePieces
                .Where(p => p.State == PuzzlePieceState.None)
                .ToList();

            if (unplacedPieces.Count > 0)
                puzzlePiecesPanel.Initialize(unplacedPieces);

            // Sort panel children by grid position so pieces return to original order.
            SortPanelPieces();

            isSweeping = false;
        }

        private void SortPanelPieces()
        {
            // Find the pieces parent — it's the parent of the first unplaced piece
            var firstUnplaced = puzzle.PuzzlePieces.FirstOrDefault(p => p.State == PuzzlePieceState.None);
            if (firstUnplaced == null) return;
            Transform parent = firstUnplaced.transform.parent;
            if (parent == null) return;

            var children = new List<Transform>();
            for (int i = 0; i < parent.childCount; i++)
                children.Add(parent.GetChild(i));

            // Sort by grid location (row then column)
            children.Sort((a, b) =>
            {
                var pa = a.GetComponent<PuzzlePiece>();
                var pb = b.GetComponent<PuzzlePiece>();
                if (pa == null && pb == null) return 0;
                if (pa == null) return 1;
                if (pb == null) return -1;
                int cmp = pa.Polygon.location.y.CompareTo(pb.Polygon.location.y);
                return cmp != 0 ? cmp : pa.Polygon.location.x.CompareTo(pb.Polygon.location.x);
            });

            for (int i = 0; i < children.Count; i++)
                children[i].SetSiblingIndex(i);
        }

        private IEnumerator FlyToPanel(PuzzlePiece piece, Vector3 target, float duration, System.Action onDone)
        {
            Transform t = piece.transform;
            Vector3 from = t.position;
            Vector3 startScale = t.localScale;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (t == null) { onDone?.Invoke(); yield break; }
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / duration);

                // Ease in-out cubic.
                float ease = p < 0.5f ? 4f * p * p * p : 1f - Mathf.Pow(-2f * p + 2f, 3f) / 2f;

                t.position = Vector3.Lerp(from, target, ease);
                // Shrink slightly as it flies to panel.
                float scale = Mathf.Lerp(1f, 0.6f, ease);
                t.localScale = startScale * scale;

                yield return null;
            }

            // Finalize: reset state and reparent to panel.
            piece.ResetToDefault();
            t.localScale = Vector3.one;

            onDone?.Invoke();
        }
    }
}
