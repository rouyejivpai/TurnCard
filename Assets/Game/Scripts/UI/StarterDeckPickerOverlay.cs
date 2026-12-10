using System;
using System.Collections.Generic;
using TMPro;
using TurnCard.Game.Battle;
using TurnCard.Game.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 开局「选初始牌组」浮层：桌上摆两个牌盒，点牌盒看预览，点下方绿色按钮确定。
    ///
    /// 背景是闭合的红幕（幕布关着的时候选），选完由流程拉开幕布进入正常战斗流程。
    /// 预览复用 <see cref="PilePanel"/>（和战斗里看牌堆是同一个面板）。
    /// </summary>
    public sealed class StarterDeckPickerOverlay : MonoBehaviour
    {
        private const string CurtainBg = "Art/UI/Flow/bg_pick_curtain";
        private const string BoxSprite = "Art/UI/Flow/deck_box_";
        private const string BtnNormal = "Art/UI/Flow/btn_green";
        private const string BtnHover = "Art/UI/Flow/btn_green_hover";

        private static readonly int[] Presets = { 1, 2 };

        private Action<int> m_OnPicked;
        private PilePanel m_Preview;
        private readonly List<StarterDeckEntry> m_Entries = new List<StarterDeckEntry>();
        private bool m_Closed;

        /// <summary>在指定父节点下打开选牌组浮层；玩家选完回调一次 preset（1 起）。</summary>
        public static StarterDeckPickerOverlay Show(Transform parent, Action<int> onPicked)
        {
            if (parent == null)
            {
                return null;
            }

            var go = new GameObject("StarterDeckPicker", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var overlay = go.AddComponent<StarterDeckPickerOverlay>();
            overlay.m_OnPicked = onPicked;
            overlay.Build();
            return overlay;
        }

        private void Build()
        {
            BattleContent content = Resources.Load<BattleContent>("BattleContent");
            if (content != null && content.StarterDeck != null)
            {
                m_Entries.AddRange(content.StarterDeck);
            }

            BuildBackground();
            BuildTitle();
            BuildBoxes();
            BuildPreview();
        }

        private void BuildBackground()
        {
            var bg = UiFactory.CreateRect(transform, "imgCurtain");
            bg.anchorMin = Vector2.zero;
            bg.anchorMax = Vector2.one;
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;

            var image = bg.gameObject.AddComponent<Image>();
            image.raycastTarget = true;      // 吃掉点击，顺便当「点空白关闭预览」

            Sprite sprite = Resources.Load<Sprite>(CurtainBg);
            if (sprite != null)
            {
                image.sprite = sprite;
                image.color = Color.white;
            }
            else
            {
                image.color = new Color(0.22f, 0.05f, 0.08f, 1f);
            }

            Button blank = bg.gameObject.AddComponent<Button>();
            blank.transition = Selectable.Transition.None;
            blank.onClick.AddListener(HidePreview);
        }

        private void BuildTitle()
        {
            var label = UiFactory.CreateLabel(transform, "txtPickTitle", "选择初始牌组",
                64f, new Color(0.98f, 0.9f, 0.72f), new Vector2(1200f, 90f),
                new Vector2(0.5f, 1f), new Vector2(0f, -90f));
            label.fontStyle = FontStyles.Bold;

            UiFactory.CreateLabel(transform, "txtPickHint", "点牌盒查看这套牌，点下方按钮确定",
                28f, new Color(0.85f, 0.8f, 0.75f), new Vector2(1200f, 44f),
                new Vector2(0.5f, 1f), new Vector2(0f, -150f));
        }

        private void BuildBoxes()
        {
            float[] xs = { -360f, 360f };

            for (int i = 0; i < Presets.Length && i < xs.Length; i++)
            {
                int preset = Presets[i];
                string deckName = DeckNameOf(preset);
                int cardCount = CardCountOf(preset);

                // 牌盒本体（可点，点了弹预览）
                var box = UiFactory.CreateRect(transform, "goDeckBox" + preset);
                box.anchorMin = new Vector2(0.5f, 0.5f);
                box.anchorMax = new Vector2(0.5f, 0.5f);
                box.pivot = new Vector2(0.5f, 0.5f);
                box.sizeDelta = new Vector2(195f, 247f);
                box.anchoredPosition = new Vector2(xs[i], 60f);

                var boxImage = box.gameObject.AddComponent<Image>();
                boxImage.raycastTarget = true;
                Sprite boxSprite = Resources.Load<Sprite>(BoxSprite + preset);
                if (boxSprite != null)
                {
                    boxImage.sprite = boxSprite;
                    boxImage.preserveAspect = true;
                }
                else
                {
                    boxImage.color = new Color(0.4f, 0.26f, 0.16f, 1f);
                }

                var boxButton = box.gameObject.AddComponent<Button>();
                boxButton.transition = Selectable.Transition.None;
                int captured = preset;
                boxButton.onClick.AddListener(() => ShowPreview(captured));

                // 名字 + 张数
                UiFactory.CreateLabel(transform, "txtDeckName" + preset, deckName,
                    40f, new Color(0.98f, 0.92f, 0.8f), new Vector2(420f, 56f),
                    new Vector2(0.5f, 0.5f), new Vector2(xs[i], -110f));

                UiFactory.CreateLabel(transform, "txtDeckCount" + preset, cardCount + " 张",
                    28f, new Color(0.8f, 0.75f, 0.68f), new Vector2(420f, 40f),
                    new Vector2(0.5f, 0.5f), new Vector2(xs[i], -158f));

                BuildSelectButton(preset, xs[i]);
            }
        }

        /// <summary>绿色凹凸按钮：悬停换成带金色描边的那张。</summary>
        private void BuildSelectButton(int preset, float x)
        {
            var go = UiFactory.CreateRect(transform, "btnPick" + preset);
            go.anchorMin = new Vector2(0.5f, 0.5f);
            go.anchorMax = new Vector2(0.5f, 0.5f);
            go.pivot = new Vector2(0.5f, 0.5f);
            go.sizeDelta = new Vector2(240f, 64f);
            go.anchoredPosition = new Vector2(x, -250f);

            var image = go.gameObject.AddComponent<Image>();
            Sprite normal = Resources.Load<Sprite>(BtnNormal);
            Sprite hover = Resources.Load<Sprite>(BtnHover);
            image.sprite = normal;
            image.raycastTarget = true;

            UiFactory.CreateLabel(go, "txtPick", "选择这套", 30f, Color.white,
                new Vector2(240f, 64f), new Vector2(0.5f, 0.5f), Vector2.zero);

            var button = go.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int captured = preset;
            button.onClick.AddListener(() => Pick(captured));

            if (hover != null)
            {
                var trigger = go.gameObject.AddComponent<EventTrigger>();
                AddTrigger(trigger, EventTriggerType.PointerEnter, () => image.sprite = hover);
                AddTrigger(trigger, EventTriggerType.PointerExit, () => image.sprite = normal);
            }
        }

        private static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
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

            // 牌堆面板铺满全屏时，第一行卡会被上沿切掉；整体往下挪一点（标题已隐藏，不担心再切字）
            var rect = (RectTransform)m_Preview.transform;
            rect.offsetMax = new Vector2(0f, -70f);
            rect.offsetMin = new Vector2(0f, 20f);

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

            // 面板自带的标题贴着屏幕最上沿，会被切掉；牌组名已经显示在牌盒下方，这里直接隐藏
            foreach (Transform child in m_Preview.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Title")
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private void HidePreview()
        {
            if (m_Preview != null && m_Preview.IsOpen)
            {
                m_Preview.Hide();
            }
        }

        private void Pick(int preset)
        {
            if (m_Closed)
            {
                return;
            }

            m_Closed = true;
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
