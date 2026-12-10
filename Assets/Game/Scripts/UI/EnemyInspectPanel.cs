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
            // 要能悬停预览卡上的 buff 图标，所以吃射线；固定状态下面板本身就是浮层
            group.blocksRaycasts = true;
            group.interactable = true;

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

            // 面板要吃射线：预览卡上的 buff 图标要能悬停。垫一层透明底，
            // 免得鼠标落在空白处时穿透到下面的真卡上。
            var blocker = new GameObject("Blocker", typeof(RectTransform), typeof(Image));
            var blockerRect = (RectTransform)blocker.transform;
            blockerRect.SetParent(m_Root, false);
            blockerRect.anchorMin = Vector2.zero;
            blockerRect.anchorMax = Vector2.one;
            blockerRect.offsetMin = Vector2.zero;
            blockerRect.offsetMax = Vector2.zero;
            var blockerImage = blocker.GetComponent<Image>();
            blockerImage.color = new Color(0f, 0f, 0f, 0.001f);
            blockerImage.raycastTarget = true;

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

            CardFaceSide side = enemy.Side == CardFaceSide.Front
                ? CardFaceSide.Back
                : CardFaceSide.Front;
            EnemyForm form = enemy.Definition.GetForm(side);
            EnemyDeathRule rule = enemy.EffectiveDeathRule;

            // 翻面后血量：那一面已经被打空过（双面死机制）就是 0 血，
            // 否则按敌人的 FlipHpMode 算（Own = 新面满血 / Inherit = 继承当前 / Ratio = 比例），
            // 和 EnemyInstance.ResolveFlipHp / ResolveDeathFlipHp 保持同一套语义。
            int hp = PreviewFlipHp(enemy, form, side);

            var preview = new EnemyInstance(enemy.Definition);
            preview.SetPreviewState(side, hp, enemy.Armor);

            // 普通 buff 正反共享：复制当前身上的（不含卡面能力）
            foreach (BuffInstance buff in enemy.Buffs.Buffs)
            {
                if (buff == null || buff.Definition == null ||
                    buff.Definition.IsAbility || buff.Definition.Hidden)
                {
                    continue;
                }

                preview.Buffs.Add(buff.Definition, buff.Stacks, buff.Remaining);
            }

            // 目标面的卡面能力 buff（开幕类）也挂上，和真翻面后一致
            string spec = side == CardFaceSide.Back
                ? enemy.Definition.BackBuffs
                : enemy.Definition.FrontBuffs;
            AddFormBuffs(preview, spec);

            if (m_Face != null)
            {
                // 先隐藏再销毁：Destroy 要等到帧末，两个卡面会同时存在一帧
                m_Face.gameObject.SetActive(false);
                Destroy(m_Face.gameObject);
                m_Face = null;
            }

            m_Face = EnemyCardView.Create(m_Root, preview);
            if (m_Face == null)
            {
                Hide();
                return;
            }

            // 预览卡不参与悬停交互，避免套娃
            var previewHover = m_Face.GetComponent<EnemyAbilityHover>();
            if (previewHover != null)
            {
                Destroy(previewHover);
            }

            var faceRect = (RectTransform)m_Face.transform;
            faceRect.anchorMin = new Vector2(0.5f, 0f);
            faceRect.anchorMax = new Vector2(0.5f, 0f);
            faceRect.pivot = new Vector2(0.5f, 0f);
            faceRect.anchoredPosition = new Vector2(0f, 4f);
            faceRect.localScale = Vector3.one;

            m_Title.text = side == CardFaceSide.Back ? "翻面后 · 背面" : "翻面后 · 正面";

            string ability = enemy.Definition.GetAbility(side);
            m_Ability.text = string.IsNullOrWhiteSpace(ability)
                ? "（这一面没有卡面能力）"
                : ability;

            m_Root.gameObject.SetActive(true);
            m_Root.SetAsLastSibling();
            PlaceNear(cardRect);
            PlayPop();
        }

        /// <summary>
        /// 预览用的「翻面后血量」。必须和 <see cref="EnemyInstance"/> 里的翻面逻辑一致：
        /// 共享血量 → 血条不动；那一面已经死过 → 0；Own → 新面满血；
        /// Inherit → 继承当前；Ratio → 满血 × 比例。
        /// </summary>
        private static int PreviewFlipHp(EnemyInstance enemy, EnemyForm form, CardFaceSide side)
        {
            if (enemy == null || enemy.Definition == null)
            {
                return 0;
            }

            // 双面死机制下，被打空过的那一面已经是 0 血，预览就要显示 0，
            // 不能拿它满血的上限冒充「翻面后会看到的样子」。
            if (side == CardFaceSide.Front && enemy.FrontKilled)
            {
                return 0;
            }

            if (side == CardFaceSide.Back && enemy.BackKilled)
            {
                return 0;
            }

            if (enemy.EffectiveDeathRule == EnemyDeathRule.SharedHp)
            {
                return enemy.Hp;
            }

            switch (enemy.Definition.FlipHpMode)
            {
                case EnemyFlipHpMode.Own:
                    return form.MaxHp;

                case EnemyFlipHpMode.Inherit:
                    return Mathf.Max(1, enemy.Hp);

                default:
                    return Mathf.Max(1, Mathf.RoundToInt(form.MaxHp * enemy.Definition.FlipHpRatio));
            }
        }

        /// <summary>把形态初始 buff（"id:层数:回合"）挂到预览实例上。</summary>
        private static void AddFormBuffs(EnemyInstance preview, string spec)
        {
            if (string.IsNullOrWhiteSpace(spec))
            {
                return;
            }

            foreach (string token in spec.Split(';'))
            {
                string entry = token.Trim();
                if (entry.Length == 0)
                {
                    continue;
                }

                string[] parts = entry.Split(':');
                if (!int.TryParse(parts[0].Trim(), out int buffId))
                {
                    continue;
                }

                int stacks = parts.Length > 1 && int.TryParse(parts[1].Trim(), out int s) ? s : 1;
                int turns = parts.Length > 2 && int.TryParse(parts[2].Trim(), out int t) ? t : -1;

                BuffDefinition definition = FindBuff(buffId);
                if (definition != null)
                {
                    preview.Buffs.Add(definition, stacks, turns);
                }
            }
        }

        private static BuffDefinition FindBuff(int id)
        {
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Buffs == null)
            {
                return null;
            }

            foreach (BuffDefinition buff in content.Buffs)
            {
                if (buff != null && buff.Id == id)
                {
                    return buff;
                }
            }

            return null;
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
