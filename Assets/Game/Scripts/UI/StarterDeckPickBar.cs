using System;
using System.Collections.Generic;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 开局选初始牌组的「桌面」组件：两个牌盒摆在场景的桌子上（屏幕下方），
    /// 每个牌盒下面一个绿色按钮，点牌盒看预览，点按钮确定。
    ///
    /// 它是战斗界面的一部分（幕布当时是关着的），不是独立界面：
    /// 选完由 BattleForm 把结果交给 RunState.NewRun，然后正常开战。
    /// </summary>
    public sealed class StarterDeckPickBar : MonoBehaviour
    {
        private const string BoxSpritePath = "Art/UI/Flow/deck_box_";
        private const string BtnNormalPath = "Art/UI/Flow/btn_green";
        private const string BtnHoverPath = "Art/UI/Flow/btn_green_hover";

        private static readonly int[] Presets = { 1, 2 };

        private Action<int> m_OnPicked;
        private PilePanel m_Preview;
        private readonly List<StarterDeckEntry> m_Entries = new List<StarterDeckEntry>();
        private bool m_Picked;

        /// <summary>在舞台上摆好两个牌盒。parent 最好是全屏的画布节点。</summary>
        public static StarterDeckPickBar Create(Transform parent, Action<int> onPicked)
        {
            if (parent == null)
            {
                return null;
            }

            var go = new GameObject("StarterDeckPickBar", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var bar = go.AddComponent<StarterDeckPickBar>();
            bar.m_OnPicked = onPicked;
            bar.Build();
            return bar;
        }

        private void Build()
        {
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.StarterDeck != null)
            {
                m_Entries.AddRange(content.StarterDeck);
            }

            // 两个牌盒并排摆在桌面（屏幕下方）
            for (int i = 0; i < Presets.Length; i++)
            {
                int preset = Presets[i];
                float x = i == 0 ? -260f : 260f;
                BuildBox(preset, x);
            }

            BuildPreview();
        }

        private void BuildBox(int preset, float x)
        {
            // 牌盒：底边贴桌面，摆在桌子中间偏下（屏幕下方）
            var box = UiFactory.CreateRect(transform, "goDeckBox" + preset);
            box.anchorMin = new Vector2(0.5f, 0f);
            box.anchorMax = new Vector2(0.5f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.sizeDelta = new Vector2(240f, 304f);
            box.anchoredPosition = new Vector2(x, 168f);

            var image = box.gameObject.AddComponent<Image>();
            image.raycastTarget = true;
            Sprite sprite = Resources.Load<Sprite>(BoxSpritePath + preset);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.preserveAspect = true;
            }
            else
            {
                image.color = new Color(0.4f, 0.26f, 0.16f, 1f);
            }

            var button = box.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int captured = preset;
            button.onClick.AddListener(() => ShowPreview(captured));

            // 牌组名 + 张数（贴在牌盒上方，别挡住盒体）
            UiFactory.CreateLabel(transform, "txtDeckName" + preset, DeckNameOf(preset),
                34f, new Color(0.98f, 0.92f, 0.8f), new Vector2(420f, 44f),
                new Vector2(0.5f, 0f), new Vector2(x, 512f));

            UiFactory.CreateLabel(transform, "txtDeckCount" + preset, CardCountOf(preset) + " 张",
                24f, new Color(0.82f, 0.76f, 0.68f), new Vector2(420f, 32f),
                new Vector2(0.5f, 0f), new Vector2(x, 480f));

            BuildPickButton(preset, x);
        }

        private void BuildPickButton(int preset, float x)
        {
            var go = UiFactory.CreateRect(transform, "btnPick" + preset);
            go.anchorMin = new Vector2(0.5f, 0f);
            go.anchorMax = new Vector2(0.5f, 0f);
            go.pivot = new Vector2(0.5f, 0f);
            go.sizeDelta = new Vector2(250f, 62f);
            go.anchoredPosition = new Vector2(x, 88f);

            var image = go.gameObject.AddComponent<Image>();
            Sprite normal = Resources.Load<Sprite>(BtnNormalPath);
            Sprite hover = Resources.Load<Sprite>(BtnHoverPath);
            image.sprite = normal;
            image.raycastTarget = true;

            UiFactory.CreateLabel(go, "txtPick", "选择这套", 28f, Color.white,
                new Vector2(250f, 62f), new Vector2(0.5f, 0.5f), Vector2.zero);

            var button = go.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int captured = preset;
            button.onClick.AddListener(() => Pick(captured));

            if (hover != null)
            {
                var trigger = go.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                AddHover(trigger, UnityEngine.EventSystems.EventTriggerType.PointerEnter, () => image.sprite = hover);
                AddHover(trigger, UnityEngine.EventSystems.EventTriggerType.PointerExit, () => image.sprite = normal);
            }
        }

        private static void AddHover(UnityEngine.EventSystems.EventTrigger trigger,
            UnityEngine.EventSystems.EventTriggerType type, Action action)
        {
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void BuildPreview()
        {
            m_Preview = PilePanel.Create(transform);
            if (m_Preview == null)
            {
                return;
            }

            m_Preview.gameObject.SetActive(false);
        }

        private void ShowPreview(int preset)
        {
            if (m_Preview == null)
            {
                return;
            }

            var cards = new List<CardInstance>();
            foreach (StarterDeckEntry entry in m_Entries)
            {
                if (entry == null || entry.Preset != preset || entry.Count <= 0)
                {
                    continue;
                }

                CardDefinition definition = FindCard(entry.CardId);
                if (definition == null)
                {
                    continue;
                }

                for (int i = 0; i < entry.Count; i++)
                {
                    cards.Add(new CardInstance(definition));
                }
            }

            m_Preview.Show(DeckNameOf(preset), cards, true);
            m_Preview.transform.SetAsLastSibling();

            // Show() 会把根节点重新拉满，所以位移必须放在 Show 之后。
            // 根节点是拉伸的、内容在固定尺寸的 "Panel" 子节点里，挪 Panel 才有效。
            Transform panel = m_Preview.transform.Find("Panel");
            if (panel is RectTransform panelRect)
            {
                panelRect.anchoredPosition = new Vector2(0f, -64f);
            }

            // 卡牌流是 ScrollRect：强制滚到顶部，否则第一行会停在视口外
            var scroll = m_Preview.GetComponentInChildren<ScrollRect>(true);
            if (scroll != null)
            {
                scroll.verticalNormalizedPosition = 1f;
            }

            foreach (Transform child in m_Preview.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Title")
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private void Pick(int preset)
        {
            if (m_Picked)
            {
                return;
            }

            m_Picked = true;
            Action<int> callback = m_OnPicked;
            m_OnPicked = null;

            if (m_Preview != null)
            {
                Destroy(m_Preview.gameObject);
                m_Preview = null;
            }

            Destroy(gameObject);
            callback?.Invoke(preset);
        }

        private string DeckNameOf(int preset)
        {
            foreach (StarterDeckEntry entry in m_Entries)
            {
                if (entry != null && entry.Preset == preset && !string.IsNullOrEmpty(entry.DeckName))
                {
                    return entry.DeckName;
                }
            }

            return "预设 " + preset;
        }

        private int CardCountOf(int preset)
        {
            int total = 0;
            foreach (StarterDeckEntry entry in m_Entries)
            {
                if (entry != null && entry.Preset == preset)
                {
                    total += Mathf.Max(0, entry.Count);
                }
            }

            return total;
        }

        private static CardDefinition FindCard(int cardId)
        {
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content == null || content.Cards == null)
            {
                return null;
            }

            foreach (CardDefinition card in content.Cards)
            {
                if (card != null && card.Id == cardId)
                {
                    return card;
                }
            }

            return null;
        }
    }
}
