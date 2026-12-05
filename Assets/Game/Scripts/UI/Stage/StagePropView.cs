using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 舞台上的「服务道具」：商店的商人 / 火堆的营火。
    ///
    /// 和 <see cref="ChestView"/> 一样是**预制体驱动**的：
    /// 尺寸、落点、阴影、标题位置全部写死在 prefab 里（
    /// <c>Resources/UI/Stage/StageMerchant.prefab</c> 与 <c>StageCampfire.prefab</c>），
    /// 想挪位置直接在 Inspector 里拖，不用改代码。
    ///
    /// 这个脚本只做三件事：换标题、绑点击、播一下出场动画。
    /// 两个 prefab 由 <c>Tools/TurnCard/生成服务道具预制体</c> 生成。
    /// </summary>
    public sealed class StagePropView : MonoBehaviour
    {
        [Header("结构")]
        [SerializeField] private Image m_Art;
        [SerializeField] private Image m_Shadow;
        [SerializeField] private TextMeshProUGUI m_Caption;
        [SerializeField] private Button m_Button;

        private Action m_OnPicked;

        /// <summary>绑点击 + 写标题（标题为空则隐藏）。尺寸和位置都来自预制体，不在这里改。</summary>
        public void Bind(string caption, Action onPick)
        {
            m_OnPicked = onPick;

            if (m_Caption != null)
            {
                bool hasCaption = !string.IsNullOrEmpty(caption);
                m_Caption.text = caption ?? string.Empty;
                m_Caption.gameObject.SetActive(hasCaption);
            }

            if (m_Button != null)
            {
                m_Button.onClick.RemoveAllListeners();
                m_Button.onClick.AddListener(OnClicked);
                m_Button.interactable = true;
            }
        }

        /// <summary>出场：从下方一点落下并淡入，和宝箱同一套手感。</summary>
        public void PlayAppear(float duration)
        {
            var rect = (RectTransform)transform;
            var group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            rect.DOKill();
            group.DOKill();

            Vector2 target = rect.anchoredPosition;
            rect.anchoredPosition = target + new Vector2(0f, -22f);
            group.alpha = 0f;

            if (duration <= 0.01f)
            {
                group.alpha = 1f;
                rect.anchoredPosition = target;
                return;
            }

            rect.DOAnchorPos(target, duration).SetEase(Ease.OutCubic);
            group.DOFade(1f, duration * 0.8f);
        }

        private void OnClicked()
        {
            if (m_Button != null)
            {
                m_Button.interactable = false;
            }

            var rect = (RectTransform)transform;
            rect.DOKill();
            rect.DOPunchScale(new Vector3(0.05f, 0.05f, 0f), 0.18f, 6, 0.6f);

            Action callback = m_OnPicked;
            m_OnPicked = null;
            callback?.Invoke();
        }
    }
}
