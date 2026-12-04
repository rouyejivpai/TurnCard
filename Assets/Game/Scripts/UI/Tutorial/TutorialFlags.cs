using UnityEngine;

namespace TurnCard.Game.UI
{
    /// <summary>
    /// 新手教程的已读标记。项目目前没有存档系统（RunState 是内存态），
    /// 教程属于「安装级」的一次性提示，所以用 PlayerPrefs 记住。
    /// 想重播用菜单 Tools/TurnCard/清除新手教程标记，或调试台 tutorial reset。
    /// </summary>
    public static class TutorialFlags
    {
        private const string BattleBasicsKey = "TurnCard.Tutorial.BattleBasics";
        private const string PowerCardKey = "TurnCard.Tutorial.PowerCard";

        /// <summary>「初次进入战斗」的操作与翻面教程是否已经看过。</summary>
        public static bool BattleBasicsSeen
        {
            get { return PlayerPrefs.GetInt(BattleBasicsKey, 0) != 0; }
            set
            {
                PlayerPrefs.SetInt(BattleBasicsKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        /// <summary>「初次见到能力牌」的教程是否已经看过。</summary>
        public static bool PowerCardSeen
        {
            get { return PlayerPrefs.GetInt(PowerCardKey, 0) != 0; }
            set
            {
                PlayerPrefs.SetInt(PowerCardKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool IsSeen(TutorialId id)
        {
            return id == TutorialId.PowerCard ? PowerCardSeen : BattleBasicsSeen;
        }

        public static void MarkSeen(TutorialId id)
        {
            if (id == TutorialId.PowerCard)
            {
                PowerCardSeen = true;
            }
            else
            {
                BattleBasicsSeen = true;
            }
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(BattleBasicsKey);
            PlayerPrefs.DeleteKey(PowerCardKey);
            PlayerPrefs.Save();
        }

        /// <summary>只清一个教程的标记，方便单独重测。</summary>
        public static void Reset(TutorialId id)
        {
            PlayerPrefs.DeleteKey(id == TutorialId.PowerCard ? PowerCardKey : BattleBasicsKey);
            PlayerPrefs.Save();
        }
    }
}
