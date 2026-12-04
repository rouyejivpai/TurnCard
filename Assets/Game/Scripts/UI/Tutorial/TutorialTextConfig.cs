using System;
using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 新手教程文案配置。放在 <c>Resources/Config/TutorialTextConfig.asset</c>，
    /// 选中资源即可在 Inspector 里改标题 / 正文 / 步数 / 按钮，不用改代码。
    ///
    /// 资源不存在时 <see cref="TutorialCatalog"/> 会退回代码里的默认文案，
    /// 所以删掉这个资源也不会导致教程不显示。
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/Data/Tutorial Text Config",
        fileName = "TutorialTextConfig")]
    public sealed class TutorialTextConfig : ScriptableObject
    {
        [Serializable]
        public sealed class StepText
        {
            [Tooltip("标题，例如「怎么出牌」")]
            public string title;

            [Tooltip("正文，支持换行")]
            [TextArea(3, 8)]
            public string body;

            [Tooltip("右上角步数，例如「1 / 3」；能力牌可留空")]
            public string stepLabel;

            [Tooltip("按钮文字，例如「继续」「知道了」")]
            public string buttonLabel;

            public static StepText From(TutorialStep step)
            {
                return new StepText
                {
                    title = step != null ? step.Title : string.Empty,
                    body = step != null ? step.Body : string.Empty,
                    stepLabel = step != null ? step.StepLabel : string.Empty,
                    buttonLabel = step != null ? step.ButtonLabel : string.Empty,
                };
            }

            /// <summary>字段留空时保留代码默认值，方便只改其中一项。</summary>
            public TutorialStep ApplyTo(TutorialStep fallback)
            {
                return new TutorialStep(
                    string.IsNullOrEmpty(title) ? fallback.Title : title,
                    string.IsNullOrEmpty(body) ? fallback.Body : body,
                    string.IsNullOrEmpty(stepLabel) ? fallback.StepLabel : stepLabel,
                    string.IsNullOrEmpty(buttonLabel) ? fallback.ButtonLabel : buttonLabel,
                    fallback.Focus);
            }
        }

        [Header("初次进入战斗 · 第 1 步")]
        public StepText battleStep1 = new StepText();

        [Header("初次进入战斗 · 第 2 步")]
        public StepText battleStep2 = new StepText();

        [Header("初次进入战斗 · 第 3 步")]
        public StepText battleStep3 = new StepText();

        [Header("初次见到能力牌")]
        public StepText powerStep = new StepText();

        /// <summary>把资源里的文案填成代码默认值（生成/重置用）。</summary>
        public void FillDefaults()
        {
            TutorialStep[] battle = TutorialCatalog.DefaultSteps(TutorialId.BattleBasics);
            battleStep1 = StepText.From(battle[0]);
            battleStep2 = StepText.From(battle[1]);
            battleStep3 = StepText.From(battle[2]);

            TutorialStep[] power = TutorialCatalog.DefaultSteps(TutorialId.PowerCard);
            powerStep = StepText.From(power[0]);
        }
    }
}
