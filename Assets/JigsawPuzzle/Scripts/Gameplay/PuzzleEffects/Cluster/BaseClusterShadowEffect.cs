using HootyBird.JigsawPuzzleEngine.Tools;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace HootyBird.JigsawPuzzleEngine.Gameplay
{
    public abstract class BaseClusterShadowEffect : MonoBehaviour
    {
        [SerializeField]
        protected RenderTexture renderTexture;
        [SerializeField]
        protected Material textureRewriteMaterial;

        protected Rect currentTextureRect;
        protected RawImage rawImage;

        public RectTransform RectTransform { get; private set; }
        public Puzzle PuzzleView { get; set; }
        public PuzzlePieceCluster AssignedCluster { get; set; }

        protected virtual void Awake()
        {
            // Configure components.
            RectTransform = GetComponent<RectTransform>();
            rawImage = GetComponent<RawImage>();
        }

        protected virtual void OnDestroy()
        {
            Clear();
        }

        public abstract void OnClusterDrag(PuzzlePiece target);

        public abstract void OnClusterDrop();

        public void AddShadowForPuzzlePiece(PuzzlePiece puzzlePiece)
        {
            Rect newPieceRect = new Rect(
                puzzlePiece.Polygon.location.x + puzzlePiece.TargetRectTransform.anchorMin.x,
                puzzlePiece.Polygon.location.y + puzzlePiece.TargetRectTransform.anchorMin.y,
                puzzlePiece.TargetRectTransform.anchorMax.x - puzzlePiece.TargetRectTransform.anchorMin.x,
                puzzlePiece.TargetRectTransform.anchorMax.y - puzzlePiece.TargetRectTransform.anchorMin.y);

            CommandBuffer commandBuffer;
            Mesh mesh;
            if (currentTextureRect.size == Vector2.zero)
            {
                // Initialize texture rect.
                currentTextureRect = new Rect(newPieceRect);
                renderTexture = new RenderTexture(
                    Mathf.RoundToInt(currentTextureRect.width * Settings.PuzzleSettings.PuzzlePiecePixelResolution),
                    Mathf.RoundToInt(currentTextureRect.height * Settings.PuzzleSettings.PuzzlePiecePixelResolution),
                    0,
                    RenderTextureFormat.R8);
                renderTexture.Create();
            }
            // Or resize render texture to fit new mask.
            else if (!currentTextureRect.Contains(newPieceRect.center))
            {
                Rect newTextureRect = new Rect();
                newTextureRect.min = Vector2.Min(currentTextureRect.min, newPieceRect.min);
                newTextureRect.max = Vector2.Max(currentTextureRect.max, newPieceRect.max);

                // Write renderTexture to temporary one.
                RenderTexture temp = RenderTexture.GetTemporary(renderTexture.descriptor);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = temp;
                GL.Clear(true, true, Color.clear);
                UnityEngine.Graphics.Blit(renderTexture, temp);
                RenderTexture.active = prev;

                // Release render texture.
                renderTexture.Release();
                renderTexture.width = Mathf.RoundToInt(newTextureRect.width * Settings.PuzzleSettings.PuzzlePiecePixelResolution);
                renderTexture.height = Mathf.RoundToInt(newTextureRect.height * Settings.PuzzleSettings.PuzzlePiecePixelResolution);
                renderTexture.Create();

                #region Write temporary renderTexture into target.

                // Write temp renderTexture into new one.
                commandBuffer = new CommandBuffer();
                commandBuffer.SetViewMatrix(Matrix4x4.TRS(new Vector3(0f, 0f, -1f), Quaternion.identity, Vector3.one));
                commandBuffer.SetRenderTarget(renderTexture);
                commandBuffer.SetProjectionMatrix(Matrix4x4.Ortho(
                    newTextureRect.min.x,
                    newTextureRect.max.x,
                    newTextureRect.min.y,
                    newTextureRect.max.y,
                    0f,
                    2f));

                mesh = new Mesh();
                mesh.vertices = new Vector3[]
                {
                    currentTextureRect.min,
                    new Vector2(currentTextureRect.min.x, currentTextureRect.max.y),
                    currentTextureRect.max,
                    new Vector2(currentTextureRect.max.x, currentTextureRect.min.y)
                };
                mesh.triangles = new int[]
                {
                    0,
                    1,
                    2,
                    0,
                    2,
                    3
                };
                mesh.uv = new Vector2[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(0, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(1, 0f),
                };

                textureRewriteMaterial.mainTexture = temp;
                commandBuffer.DrawMesh(
                    mesh,
                    Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one),
                    textureRewriteMaterial,
                    0);

                UnityEngine.Graphics.ExecuteCommandBuffer(commandBuffer);
                Destroy(mesh);

                #endregion

                // Release temporary.
                RenderTexture.ReleaseTemporary(temp);
                currentTextureRect = new Rect(newTextureRect);
            }

            #region Add puzzlePiece too renderTexture.

            // Configure command buffer.
            commandBuffer = new CommandBuffer();
            commandBuffer.SetViewMatrix(Matrix4x4.TRS(new Vector3(0f, 0f, -1f), Quaternion.identity, Vector3.one));
            commandBuffer.SetRenderTarget(renderTexture);
            commandBuffer.SetProjectionMatrix(Matrix4x4.Ortho(
                currentTextureRect.min.x,
                currentTextureRect.max.x,
                currentTextureRect.min.y,
                currentTextureRect.max.y,
                0f,
                2f));

            mesh = new Mesh();
            mesh.vertices = new Vector3[]
            {
                    newPieceRect.min,
                    new Vector2(newPieceRect.min.x, newPieceRect.max.y),
                    newPieceRect.max,
                    new Vector2(newPieceRect.max.x, newPieceRect.min.y)
            };
            mesh.triangles = new int[]
            {
                    0,
                    1,
                    2,
                    0,
                    2,
                    3
            };
            mesh.uv = new Vector2[]
            {
                    puzzlePiece.TargetMeshEffect.MaskRect.min,
                    new Vector2(puzzlePiece.TargetMeshEffect.MaskRect.min.x, puzzlePiece.TargetMeshEffect.MaskRect.max.y),
                    puzzlePiece.TargetMeshEffect.MaskRect.max,
                    new Vector2(puzzlePiece.TargetMeshEffect.MaskRect.max.x, puzzlePiece.TargetMeshEffect.MaskRect.min.y)
            };

            commandBuffer.DrawMesh(
                mesh,
                Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one),
                puzzlePiece.RenderTarget.material,
                0);

            UnityEngine.Graphics.ExecuteCommandBuffer(commandBuffer);
            Destroy(mesh);

            #endregion

            rawImage.texture = renderTexture;
            RectTransform.pivot = (new Vector2(puzzlePiece.Cluster.Left.Polygon.location.x, puzzlePiece.Cluster.Bottom.Polygon.location.y) - currentTextureRect.min) / currentTextureRect.size;
            RectTransform.sizeDelta = new Vector2(
                currentTextureRect.width * PuzzleView.PuzzlePieceRectSize,
                currentTextureRect.height * PuzzleView.PuzzlePieceRectSize);
        }

        public virtual void Clear()
        {
            if (renderTexture)
            {
                renderTexture.Release();
                Destroy(renderTexture);
            }
        }
    }
}
