"""Save the bot matchups the live server kept (api/bot-matchups), for rate-bots.py --server-matchups.

One request: what the server played to rate its bots, by ruleset and pair, so that local ratings count those games
too (the user, 2026-12-31: "integrate our local calculations in -- if that's possible without causing another
abusive load on their servers").

Usage: fetch-matchups.py [--url https://zaturnava.runasp.net] [--out artifacts/background/server-matchups.json]
"""

import argparse
import json
import os
import urllib.request


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--url", default="https://zaturnava.runasp.net")
    parser.add_argument("--out", default="artifacts/background/server-matchups.json")
    options = parser.parse_args()
    request = urllib.request.Request(options.url + "/api/bot-matchups", headers={"User-Agent": "zaturnava-ratings"})
    with urllib.request.urlopen(request, timeout=120) as response:
        matchups = json.load(response)
    os.makedirs(os.path.dirname(options.out) or ".", exist_ok=True)
    with open(options.out, "w", encoding="utf-8", newline="\n") as out:
        json.dump(matchups, out, indent=2)
    games = {}
    for each in matchups:
        games[each["ruleset"]] = games.get(each["ruleset"], 0) + each["won"] + each["lost"] + each["drawn"]
    for ruleset, count in sorted(games.items()):
        print(f"{ruleset}: {count} games")
    print(f"saved {len(matchups)} pairings to {options.out}")


if __name__ == "__main__":
    main()
