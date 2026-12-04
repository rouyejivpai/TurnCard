using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>两个教程的 id。顺序即优先级：战斗教程先于能力牌教程。</summary>
    public enum TutorialId
    {
        BattleBasics = 0,
        PowerCard = 1,
    }

    /// <summary>教程每一步要把遮罩洞挖在哪个元素上。</summary>
    public enum TutorialFocus
    {
        Hand,
        EndTurnButton,

        /// <summary>具体某张手牌（能力牌教程用）。</summary>
        SpecificCard,
    }

    /// <summary>一步教程：标题、正文、步数、按钮文字、聚焦对象。</summary>
    public sealed class TutorialStep
    {
        public TutorialStep(string title, string body, string stepLabel, string buttonLabel,
            TutorialFocus focus)
        {
            Title = title;
            Body = body;
            StepLabel = stepLabel;
            ButtonLabel = buttonLabel;
            Focus = focus;
        }

        public string Title { get; }
        public string Body { get; }
        public string StepLabel { get; }
        public string ButtonLabel { get; }
        public TutorialFocus Focus { get; }
    }

    /// <summary>
    /// 新手教程的步骤。文案优先读 <c>Resources/Config/TutorialTextConfig</c>，
    /// 资源不存在或某项留空时退回这里的默认值。
    /// </summary>
    public static class TutorialCatalog
    {
        private const string ConfigResourcePath = "Config/TutorialTextConfig";

        private static readonly TutorialStep[] s_BattleBasics =
        {
            new TutorialStep(
                "怎么出牌",
                "需要指定敌人的牌：按住卡牌，拖到正前方的敌人身上，再松开。\n" +
                "其余牌：直接单击使用。\n" +
                "拖动时卡牌不会跟着鼠标走，这是正常的。",
                "1 / 3", "继续", TutorialFocus.Hand),

            new TutorialStep(
                "用过的牌会翻面",
                "使用后，卡牌不会进入弃牌堆，而是留在手牌里翻到另一面。\n" +
                "两面各有自己的费用与效果，下一次使用的是翻过来的这一面。\n" +
                "只有回合结束时，手牌才会全部进入右下角的弃牌堆。",
                "2 / 3", "继续", TutorialFocus.Hand),

            new TutorialStep(
                "结束回合",
                "点右下角的「结束回合」，敌人会按它卡面上的行动出手。\n" +
                "敌人卡上的数字，就是它下回合要做的事。",
                "3 / 3", "知道了", TutorialFocus.EndTurnButton),
        };

        private static readonly TutorialStep[] s_PowerCard =
        {
            new TutorialStep(
                "能力牌",
                "类型标识写着「能力」的牌是能力牌。\n" +
                "只要它朝上的这一面是能力牌，效果就持续生效，不需要使用它。\n" +
                "翻到另一面、或离开手牌时，效果立刻失效。",
                "1 / 1", "知道了", TutorialFocus.SpecificCard),
        };

        /// <summary>代码里的默认步骤；配置资源生成/重置时也用它。</summary>
        public static TutorialStep[] DefaultSteps(TutorialId id)
        {
            return id == TutorialId.PowerCard ? s_PowerCard : s_BattleBasics;
        }

        public static TutorialStep[] Steps(TutorialId id)
        {
            TutorialTextConfig config = Resources.Load<TutorialTextConfig>(ConfigResourcePath);
            if (config == null)
            {
                return DefaultSteps(id);
            }

            TutorialStep[] defaults = DefaultSteps(id);
            if (id == TutorialId.PowerCard)
            {
                return new[] { Apply(config.powerStep, defaults[0]) };
            }

            return new[]
            {
                Apply(config.battleStep1, defaults[0]),
                Apply(config.battleStep2, defaults[1]),
                Apply(config.battleStep3, defaults[2]),
            };
        }

        public static string DisplayName(TutorialId id)
        {
            return id == TutorialId.PowerCard ? "能力牌" : "战斗操作";
        }

        private static TutorialStep Apply(TutorialTextConfig.StepText text, TutorialStep fallback)
        {
            return text == null ? fallback : text.ApplyTo(fallback);
        }
    }
}
