using DG.Tweening;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 敌人卡背面预览：悬停敌人卡时，在它旁边弹出「翻面后」的样子。
    /// 面板复用 <see cref="EnemyCardView"/>，所以立绘、卡框、血条样式与真卡一致。
    /// 预览只是看的：CanvasGroup 关掉射线，不会挡住下面真正要点的卡。
    /// </summary>
    public sealed class EnemyInspectPanel : MonoBehaviour
    {
        private const float PreviewScale = 1.15f;
        private const float Gap = 18f;

        private RectTransform m_Root;
        private RectTransform m_CanvasRect;
        private EnemyCardView m_Face;
        private TextMeshProUGUI m_Title;
        private TextMeshProUGUI m_Ability;

        public bool IsVisible => m_Root != null && m_Root.gameObject.activeSelf;

        public static EnemyInspectPanel Create(Transform parent)
        {
            var go = new GameObject("EnemyInspectPanel", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 2000;
            go.AddComponent<GraphicRaycaster>();

            var group = go.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var root = (RectTransform)go.transform;
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = Vector2.zero;

            var panel = go.AddComponent<EnemyInspectPanel>();
            panel.Build(root, parent as RectTransform);
            go.SetActive(false);
            return panel;
        }

        private void Build(RectTransform root, RectTransform canvasRect)
        {
            m_Root = root;
            m_CanvasRect = canvasRect;

            Vector2 card = EnemyCardView.DefaultSize;
            float width = (card.x > 0f ? card.x : 192f) * PreviewScale;
            float height = (card.y > 0f ? card.y : 256f) * PreviewScale;
            m_Root.sizeDelta = new Vector2(width, height + 76f);

            m_Title = UiFactory.CreateLabel(m_Root, "Title", "翻面后", 20,
                new Color(0.72f, 0.74f, 0.80f), new Vector2(width, 28f),
                new Vector2(0.5f, 1f), new Vector2(0f, -6f));
            m_Title.raycastTarget = false;

            m_Ability = UiFactory.CreateLabel(m_Root, "Ability", string.Empty, 16,
                new Color(0.92f, 0.90f, 0.84f), new Vector2(width - 20f, 42f),
                new Vector2(0.5f, 1f), new Vector2(0f, -36f));
            m_Ability.alignment = TextAlignmentOptions.TopLeft;
        }

        /// <summary>显示这只敌人「翻面后」的卡面；在它旁边弹出。</summary>
        public void Show(EnemyInstance enemy, RectTransform cardRect)
        {
            if (enemy == null || enemy.Definition == null)
            {
                Hide();
                return;
            }

            // 造一个只用于预览的实例，朝向取与当前相反的一面
            var preview = new EnemyInstance(enemy.Definition);
            if (enemy.Side == CardFaceSide.Front)
            {
                preview.ForceFlip();
            }

            if (m_Face != null)
            {
                Destroy(m_Face.gameObject);
                m_Face = null;
            }

            m_Face = EnemyCardView.Create(m_Root, preview);
            if (m_Face == null)
            {
                Hide();
                return;
            }

            var faceRect = (RectTransform)m_Face.transform;
            faceRect.anchorMin = new Vector2(0.5f, 0f);
            faceRect.anchorMax = new Vector2(0.5f, 0f);
            faceRect.pivot = new Vector2(0.5f, 0f);
            faceRect.anchoredPosition = new Vector2(0f, 4f);
            faceRect.localScale = Vector3.one;

            m_Title.text = preview.Side == CardFaceSide.Back ? "翻面后 · 背面" : "翻面后 · 正面";

            string ability = enemy.Definition.GetAbility(preview.Side);
            m_Ability.text = string.IsNullOrWhiteSpace(ability)
                ? "（这一面没有卡面能力）"
                : ability;

            m_Root.gameObject.SetActive(true);
            m_Root.SetAsLastSibling();
            PlaceNear(cardRect);
            PlayPop();
        }

        public void Hide()
        {
            if (m_Root == null)
            {
                return;
            }

            m_Root.DOKill();
            m_Root.gameObject.SetActive(false);
        }

        /// <summary>贴到卡牌右上角；贴不下时翻到左边 / 下面，保证整块都在画面内。</summary>
        private void PlaceNear(RectTransform cardRect)
        {
            if (cardRect == null || m_CanvasRect == null)
            {
                return;
            }

            var corners = new Vector3[4];
            cardRect.GetWorldCorners(corners);

            Vector2 topRight = WorldToCanvasLocal(corners[2]);
            Vector2 topLeft = WorldToCanvasLocal(corners[1]);

            Vector2 size = m_Root.sizeDelta;
            Vector2 canvasSize = m_CanvasRect.rect.size;

            Vector2 pos = topRight + new Vector2(Gap, Gap);

            if (pos.x + size.x > canvasSize.x * 0.5f)
            {
                pos.x = topLeft.x - Gap - size.x;
            }

            if (pos.y + size.y > canvasSize.y * 0.5f)
            {
                pos.y = canvasSize.y * 0.5f - size.y;
            }

            m_Root.anchoredPosition = pos;
        }

        private Vector2 WorldToCanvasLocal(Vector3 world)
        {
            Camera uiCamera = UiSpace.ScreenCamera(m_CanvasRect);

            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                m_CanvasRect, screen, uiCamera, out Vector2 local);
            return local;
        }

        private void PlayPop()
        {
            m_Root.DOKill();
            m_Root.localScale = Vector3.one * 0.92f;
            m_Root.DOScale(Vector3.one, 0.12f).SetEase(Ease.OutQuad);
        }
    }
}
