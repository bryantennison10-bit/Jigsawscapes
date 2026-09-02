using HootyBird.JigsawPuzzleEngine.Gameplay;
using HootyBird.JigsawPuzzleEngine.Services;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Menu
{
    /// <summary>
    /// Shuffles the order of puzzle pieces in the bottom pieces panel.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ShuffleButton : MonoBehaviour
    {
        [SerializeField]
        private Puzzle puzzle;
        [SerializeField]
        private PuzzlePiecesPanel puzzlePiecesPanel;

        private Button button;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            if (puzzle == null || puzzle.PuzzlePieces == null)
                return;

            AudioService.Instance.PlaySfx("menu-click", .4f);

            // Collect all pieces currently in the bottom panel (state = None).
            List<PuzzlePiece> panelPieces = puzzle.PuzzlePieces
                .Where(p => p.State == PuzzlePieceState.None)
                .ToList();

            if (panelPieces.Count <= 1)
                return;

            // Fisher-Yates shuffle on sibling indices.
            for (int i = panelPieces.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                // Swap sibling indices.
                int siblingA = panelPieces[i].transform.GetSiblingIndex();
                int siblingB = panelPieces[j].transform.GetSiblingIndex();
                panelPieces[i].transform.SetSiblingIndex(siblingB);
                panelPieces[j].transform.SetSiblingIndex(siblingA);
            }
        }
    }
}
