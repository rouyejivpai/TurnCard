"""把设计者模式保存的「初始卡组」写回 DataTables/StarterDeck.xlsx。

设计者模式改的是 SO 资产，而「生成 SO」是拿 xlsx 重建资产的 ——
不回写的话，设计者里的改动下次生成就会被覆盖掉。这个脚本负责回写。

用法（由 DesignerScreen 在保存时调用）：
    python sync_starter_deck.py <StarterDeck.xlsx> <rows.json>

rows.json 是数组，每项：
    {"id":1,"cardId":1,"count":4,"preset":1,"deckName":"初始牌组 A"}
"""
import json
import sys

import openpyxl

HEADER = ["id", "cardId", "count", "preset", "deckName"]


def main():
    if len(sys.argv) < 3:
        print("usage: sync_starter_deck.py <xlsx> <rows.json>")
        return 2

    xlsx_path, json_path = sys.argv[1], sys.argv[2]

    with open(json_path, "r", encoding="utf-8") as f:
        rows = json.load(f)

    try:
        wb = openpyxl.load_workbook(xlsx_path)
    except Exception as ex:                      # noqa: BLE001
        print("打开 xlsx 失败:", ex)
        return 3

    ws = wb.active

    # 表头按约定写死一行，其余全部清掉重写
    for r in range(ws.max_row, 0, -1):
        ws.delete_rows(r)

    ws.append(HEADER)
    for row in rows:
        ws.append([
            int(row["id"]),
            int(row["cardId"]),
            int(row["count"]),
            int(row["preset"]),
            row.get("deckName") or "",
        ])

    wb.save(xlsx_path)
    print("已写回", len(rows), "行 →", xlsx_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
