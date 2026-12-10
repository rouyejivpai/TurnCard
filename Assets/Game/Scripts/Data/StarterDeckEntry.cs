using UnityEngine;

namespace TurnCard.Game.Data
{
    /// <summary>
    /// 初始牌组的一行：某个预设里，某种卡放几张。
    ///
    /// 由 <c>DataTables/StarterDeck.xlsx</c> 生成。列：<c>id</c>（行主键，资产名）、
    /// <c>cardId</c>（卡牌 id）、<c>count</c>（张数）、<c>preset</c>（第几套预设，1 起）、
    /// <c>name</c>（这套预设的显示名）。
    ///
    /// 以前 <c>id</c> 就是卡牌 id，加了第二套预设后同一张牌会在两个预设里各出现一次，
    /// 主键必须独立，所以拆出 <c>cardId</c>。
    /// </summary>
    [CreateAssetMenu(menuName = "TurnCard/Data/Starter Deck Entry", fileName = "StarterDeckEntry")]
    public sealed class StarterDeckEntry : ScriptableObject
    {
        [Tooltip("行主键（资产名），与卡牌 id 无关")]
        [SerializeField] private int m_Id;

        [Tooltip("对应 Cards 表里的卡牌 id")]
        [SerializeField] private int m_CardId;

        [Tooltip("初始牌组里放几张")]
        [SerializeField] private int m_Count;

        [Tooltip("第几套初始预设，从 1 开始")]
        [SerializeField] private int m_Preset = 1;

        [Tooltip("这套预设的显示名（同一 preset 的每行写一样的值）")]
        [SerializeField] private string m_DeckName;

        public int Id => m_Id;
        public int CardId => m_CardId;
        public int Count => m_Count;
        public int Preset => m_Preset <= 0 ? 1 : m_Preset;
        public string DeckName => m_DeckName;
    }
}
