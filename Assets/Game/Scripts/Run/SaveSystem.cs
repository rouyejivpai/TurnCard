using System;
using System.IO;
using UnityEngine;

namespace TurnCard.Game.Run
{
    /// <summary>
    /// 一局游戏的存档数据（JSON 用，字段必须是 public）。
    /// 只存「整局」层面的东西：血量、金币、牌组、路线进度。
    /// 战斗内的手牌、buff 不存 —— 读档后从路线选择重新开战。
    /// </summary>
    [Serializable]
    public sealed class RunSaveData
    {
        /// <summary>2 = 增加幕 / 场（Act / Floor）；老档没有这两列，读取时按第 1 幕第 1 场兜底。</summary>
        public int Version = 2;
        public int MaxHp;
        public int Hp;
        public int Gold;
        public int[] Deck;
        public int NodeIndex;
        public int RouteStep;
        public int Act;
        public int Floor;
        public string SavedAt;
    }

    /// <summary>
    /// 存档读写：一局一档，存在 <c>Application.persistentDataPath</c> 下。
    /// 写文件用临时文件 + 替换，避免写到一半崩溃把旧档写坏。
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "turncard_run.json";
        private const string TempFileName = "turncard_run.json.tmp";

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>磁盘上是否有存档。</summary>
        public static bool HasSave => File.Exists(SavePath);

        /// <summary>保存当前这一局；返回是否成功。</summary>
        public static bool SaveRun(RunState state)
        {
            if (state == null)
            {
                return false;
            }

            try
            {
                RunSaveData data = state.ExportSave();
                data.SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                string dir = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(data, true);
                string temp = Path.Combine(Path.GetDirectoryName(SavePath) ?? string.Empty, TempFileName);
                File.WriteAllText(temp, json, new System.Text.UTF8Encoding(false));

                // .NET Standard 2.0 没带 File.Replace 的跨平台保证，先删再搬
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }

                File.Move(temp, SavePath);
                Debug.Log("[存档] 已保存：" + SavePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[存档] 保存失败：" + e);
                return false;
            }
        }

        /// <summary>读取存档并恢复成当前局；没有存档或读失败时返回 null。</summary>
        public static RunState LoadRun()
        {
            if (!HasSave)
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(SavePath);
                RunSaveData data = JsonUtility.FromJson<RunSaveData>(json);
                if (data == null || data.Deck == null || data.Deck.Length == 0)
                {
                    Debug.LogWarning("[存档] 文件内容不完整，忽略。");
                    return null;
                }

                RunState state = RunState.Restore(data);
                EncounterDraw.ResetAll();
                Debug.Log("[存档] 已读取：" + SavePath);
                return state;
            }
            catch (Exception e)
            {
                Debug.LogError("[存档] 读取失败：" + e);
                return null;
            }
        }

        /// <summary>只读存档信息（主菜单显示「继续游戏」用），不改变当前局。</summary>
        public static RunSaveData Peek()
        {
            if (!HasSave)
            {
                return null;
            }

            try
            {
                return JsonUtility.FromJson<RunSaveData>(File.ReadAllText(SavePath));
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                    Debug.Log("[存档] 已删除：" + SavePath);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[存档] 删除失败：" + e);
            }
        }
    }
}
