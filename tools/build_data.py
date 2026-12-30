"""Rebuild the offline season index and synchronize the HTML edition."""
import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "data"


def rows(filename):
    with (DATA / "csv" / filename).open(encoding="utf-8-sig", newline="") as source:
        yield from csv.DictReader(source)


def build_index():
    heroes = {}
    variants = {"5550": "KDA", "5551": "真实伤害"}
    for row in rows("英雄_主赛季_一星.csv"):
        key = row["基础ID"]
        name = row["名称"] + variants.get(key, "")
        tags = (row["种族ID"] + "|" + row["职业ID"]).split("|")
        heroes[key] = [name, int(row["费用"]), sorted(set(tags) - {"0", "-1", ""}), {}]

    for row in rows("英雄_全部487条.csv"):
        key = row["基础ID"]
        if key in heroes:
            attrs = ["生命值", "护甲", "魔抗", "攻击力", "攻速"]
            heroes[key][3][row["星级"]] = [float(row[field]) for field in attrs]

    traits = {}
    for row in rows("羁绊_49个.csv"):
        tiers = [int(value) for value in row["档位人数"].split("|")]
        traits[row["checkId"]] = [row["名称"], tiers]

    if len({hero[0] for hero in heroes.values()}) != len(heroes):
        raise ValueError("检测到重名英雄，请在 variants 中标注形态")
    for name, cost, tags, stats in heroes.values():
        if cost < 0 or set(tags) - traits.keys() or set("123") - stats.keys():
            raise ValueError(f"{name} 的费用、羁绊或星级数据异常")
    return heroes, traits


if __name__ == "__main__":
    heroes, traits = build_index()
    payload = json.dumps([heroes, traits], ensure_ascii=False, allow_nan=False)
    web = ROOT / "app" / "assistant.html"
    html = web.read_text(encoding="utf-8")
    marker = "const [H,T]="
    start = html.index(marker) + len(marker)
    _, length = json.JSONDecoder().raw_decode(html[start:])
    web.write_text(html[:start] + payload.replace("<", r"\u003c") + html[start+length:],
                   encoding="utf-8", newline="\n")
    (DATA / "season.json").write_text(payload, encoding="utf-8")
    print(f"{len(heroes)} heroes, {len(traits)} traits")
