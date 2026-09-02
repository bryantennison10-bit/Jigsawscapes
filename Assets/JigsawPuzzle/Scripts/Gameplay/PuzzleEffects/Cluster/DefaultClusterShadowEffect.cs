using HootyBird.JigsawPuzzleEngine.Tween;
using UnityEngine;

namespace HootyBird.JigsawPuzzleEngine.Gameplay
{
    /// <summary>
    /// Basic cluster shadow effect with simple colorTween and offset.
    /// </summary>
    public class DefaultClusterShadowEffect : BaseClusterShadowEffect
    {
        [SerializeField]
        private Vector2 shadowOffset;

        private ColorTween colorTween;

        public bool State { get; private set; }

        protected override void Awake()
        {
            base.Awake();

            colorTween = GetComponent<ColorTween>();
        }

        public override void OnClusterDrag(PuzzlePiece target)
        {
            if (!State)
            {
                State = true;
                colorTween.PlayForward(false);

                // Assign this piece as parent for shadow effect.
                transform.SetParent(target.RectTransform);
                transform.SetAsFirstSibling();
                transform.position = new Vector3(
                    target.Cluster.Min.x,
                    target.Cluster.Min.y,
                    target.transform.position.z);

                // Apply offset.
                transform.localPosition += (Vector3)shadowOffset;
            }
        }

        public override void OnClusterDrop()
        {
            if (State)
            {
                colorTween.PlayBackward(false);
                State = false;
            }
        }
    }
}
