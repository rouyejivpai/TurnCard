using System;
using DG.Tweening;
using TMPro;
using TurnCard.Game.Run;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 路线上的一个节点选项：像素剧本页。
    ///
    /// 结构来自 <c>Resources/UI/Stage/RouteOption</c>：
    /// 羊皮纸 + 红幕头 + 金框 + 舞台聚光，中间放节点剪影。
    /// 敌人节点（普通 / 精英 / 首领）放敌人剪影；火堆 / 商店放各自图标。
    /// </summary>
    public sealed class RouteOptionView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const string PrefabResourcePath = "UI/Stage/RouteOption";

        [Header("结构")]
        [SerializeField] private Button m_Button;
        [SerializeField] private Image m_Background;
        [SerializeField] private Image m_Silhouette;
        [SerializeField] private TextMeshProUGUI m_Kicker;
        [SerializeField] private TextMeshProUGUI m_Label;
        [SerializeField] private TextMeshProUGUI m_Hint;
        [SerializeField] private Image m_Seal;
        [SerializeField] private Image m_Underline;

        [Header("剪影（按节点类型换图）")]
        [SerializeField] private Sprite m_NormalSilhouette;
        [SerializeField] private Sprite m_EliteSilhouette;
        [SerializeField] private Sprite m_BossSilhouette;
        [SerializeField] private Sprite m_RestSilhouette;
        [SerializeField] private Sprite m_ShopSilhouette;

        [Tooltip("把怪物原画压成墨色剪影的 UI 材质（TurnCard/UISilhouette）")]
        [SerializeField] private Material m_SilhouetteMaterial;

        private Action<int> m_OnPick;
        private int m_Index;
        private Material m_SilhouetteInstance;

        private void Awake()
        {
            if (m_SilhouetteMaterial == null)
            {
                m_SilhouetteMaterial = Resources.Load<Material>("Materials/RouteSilhouette");
            }

            if (m_Silhouette != null)
            {
                if (m_SilhouetteMaterial != null)
                {
                    // 每张卡单独一份材质：怪物原画走色键，手绘剪影走 alpha
                    m_SilhouetteInstance = new Material(m_SilhouetteMaterial);
                    m_Silhouette.material = m_SilhouetteInstance;
                }

                // 剪影颜色由材质决定，Image 顶点色保持白色
                m_Silhouette.color = Color.white;
            }
        }

        private void OnDestroy()
        {
            if (m_SilhouetteInstance != null)
            {
                Destroy(m_SilhouetteInstance);
                m_SilhouetteInstance = null;
            }
        }

        public void Bind(int index, string label, MapNodeType type, Sprite enemyArt,
            Color accent, Action<int> onPick)
        {
            m_Index = index;
            m_OnPick = onPick;

            if (m_Kicker != null)
            {
                m_Kicker.text = KickerFor(type);
            }

            if (m_Label != null)
            {
                m_Label.text = label ?? string.Empty;
            }

            if (m_Hint != null)
            {
                m_Hint.text = HintFor(type);
            }

            if (m_Underline != null)
            {
                m_Underline.color = accent;
            }

            if (m_Seal != null)
            {
                // 蜡封保留一点红，只染类型色，避免变成塑料蓝/绿
                m_Seal.color = Color.Lerp(accent, new Color(0.55f, 0.12f, 0.12f), 0.55f);
            }

            if (m_Silhouette != null)
            {
                Sprite silhouette = SilhouetteFor(type, enemyArt);
                m_Silhouette.sprite = silhouette;
                m_Silhouette.enabled = silhouette != null;

                if (m_SilhouetteInstance != null)
                {
                    // 只有普通/精英的怪物正面原画需要色键；其余手绘剪影直接按 alpha
                    m_SilhouetteInstance.SetFloat("_UseAlpha", enemyArt != null ? 0f : 1f);
                }
            }

            if (m_Button == null)
            {
                return;
            }

            m_Button.onClick.RemoveAllListeners();
            m_Button.onClick.AddListener(() =>
            {
                Action<int> callback = m_OnPick;
                m_OnPick = null;
                callback?.Invoke(m_Index);
            });
            m_Button.interactable = true;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            transform.DOKill();
            transform.DOScale(1.035f, 0.12f).SetEase(Ease.OutQuad);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            transform.DOKill();
            transform.DOScale(1f, 0.12f).SetEase(Ease.OutQuad);
        }

        private void OnDisable()
        {
            transform.DOKill();
            transform.localScale = Vector3.one;
        }

        private Sprite SilhouetteFor(MapNodeType type, Sprite enemyArt)
        {
            switch (type)
            {
                case MapNodeType.Battle:
                    return enemyArt != null ? enemyArt : m_NormalSilhouette;
                case MapNodeType.Elite:
                    return enemyArt != null ? enemyArt : m_EliteSilhouette;
                case MapNodeType.Boss:
                    return m_BossSilhouette;
                case MapNodeType.Rest:
                    return m_RestSilhouette;
                case MapNodeType.Shop:
                    return m_ShopSilhouette;
                default:
                    return m_NormalSilhouette;
            }
        }

        private static string KickerFor(MapNodeType type)
        {
            switch (type)
            {
                case MapNodeType.Elite:
                    return "下一幕 · 强敌";
                case MapNodeType.Boss:
                    return "终幕 · 首领";
                case MapNodeType.Rest:
                    return "幕间 · 休整";
                case MapNodeType.Shop:
                    return "幕间 · 交易";
                default:
                    return "下一幕 · 遭遇";
            }
        }

        private static string HintFor(MapNodeType type)
        {
            switch (type)
            {
                case MapNodeType.Rest:
                    return "点击休整";
                case MapNodeType.Shop:
                    return "点击交易";
                default:
                    return "点击揭幕";
            }
        }
    }
}
