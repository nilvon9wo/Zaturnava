"""Download the server's finished games, for the bots to be checked against (BlunderRun):

    py -3 scripts/fetch-histories.py [--server https://zaturnava.runasp.net/] [--out artifacts/blunders/histories.json]
                                     [--most N]
    py -3 scripts/fetch-histories.py --game GAME_ID       (one game, finished or not)
    py -3 scripts/fetch-histories.py --report REPORT_ID [--test-history]
                                                          (a bug report, and its game; for the bots' tests too)
    py -3 scripts/fetch-histories.py --reports            (every bug report, and each one's game)
    py -3 scripts/fetch-histories.py --new                (as --reports, only those not saved already)
    py -3 scripts/fetch-histories.py --open N             (the newest N games not over, to artifacts/reports/open.json:
                                                           to find the game a report sent from the lobby names)

Writes every finished game's history as one JSON array: the finished games listed a page at a time (api/games), each
one's history then fetched alone, a little apart, as the shared server asks; api/history, which then sent them all in
one answer, answered nothing at all once there were a few hundred (2026-12-17), and now pages them too, but a game
fetched alone that is gone says so. --most keeps to the newest so many games.
With the file there, the BotRunner tests'
BlunderRun replays each game and looks for bots' moves that lost a piece at once; without it, BlunderRun is skipped.
With --game, that one game's history, as a one-game array, to artifacts/reports/GAME_ID.json; with --report, the
report (api/bug-reports/REPORT_ID) to artifacts/reports/REPORT_ID.report.json, and its game's history, cut to the
point the game had reached when the report was sent, beside it as REPORT_ID.game.json; with --reports, each report
so, and the list of them as artifacts/reports/reports.json.
"""

import argparse
import json
import os
import time
import urllib.error
import urllib.request

# The most games the server lists at once (GameQuery.MaximumPageSize).
PAGE_SIZE = 100
# Seconds between requests, so that a long fetch stays well within the server's limits.
PAUSE = 0.25
# Where the bots' tests keep reported games (ReportedBlundersTest).
TEST_HISTORIES = os.path.join("tests", "Bots", "Zaturnava.Bots.Test", "Histories")


def fetched(server, path):
    """The JSON the server answers at the path."""
    request = urllib.request.Request(server.rstrip("/") + "/" + path, headers={"User-Agent": "histories"})
    for wait in (5, 15, 45, None):
        try:
            with urllib.request.urlopen(request, timeout=120) as response:
                return json.load(response)
        except urllib.error.HTTPError as error:
            # too busy (429), or the server between deploys (503): wait, and ask again
            if error.code not in (429, 503) or wait is None:
                raise
            time.sleep(wait)
    raise AssertionError("the last wait raises")  # never reached: the last try answers or raises


def written(path, value):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as out:
        json.dump(value, out, indent=1)
    return path


def save_report(server, folder, report, for_tests=False):
    """The report, and its game's history cut to the point it was sent at, beside it; with `for_tests`, that history
    also as the bots' tests keep a reported game (Histories/GAME8.json, one compact object, or GAME8-REPORT8.json if the
    game is kept already), to pin the blunder with a test on the real position."""
    written(os.path.join(folder, report["id"] + ".report.json"), report)
    try:
        history = fetched(server, f"api/games/{report['gameId']}/history")
    except urllib.error.HTTPError as error:
        print(f"{report['id'][:8]} {report['description'][:70]!r}: game {report['gameId'][:8]} {error.code}, skipped")
        return
    history["actions"] = history["actions"][: report["actions"]]
    path = written(os.path.join(folder, report["id"] + ".game.json"), [history])
    print(f"{report['id'][:8]} {report['description'][:70]!r}: game {report['gameId'][:8]}, to {path}")
    if for_tests:
        kept = os.path.join(TEST_HISTORIES, report["gameId"][:8] + ".json")
        if os.path.exists(kept):
            # another report of the same game is kept there, cut elsewhere, and tests replay it
            kept = os.path.join(TEST_HISTORIES, f"{report['gameId'][:8]}-{report['id'][:8]}.json")
        with open(kept, "w", encoding="utf-8") as out:
            json.dump(history, out, separators=(",", ":"))
        print(f"  and for the bots' tests, to {kept}")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--server", default="https://zaturnava.runasp.net/")
    parser.add_argument("--out", default=os.path.join("artifacts", "blunders", "histories.json"))
    parser.add_argument("--game")
    parser.add_argument("--report")
    parser.add_argument("--reports", action="store_true")
    parser.add_argument("--new", action="store_true",
                        help="as --reports, but only the reports not saved already")
    parser.add_argument("--most", type=int, help="only the newest so many finished games")
    parser.add_argument("--test-history", action="store_true",
                        help="with --report or --game, keep its game for the bots' tests too")
    parser.add_argument("--open", type=int, metavar="N",
                        help="list the newest N games not over, to find a game a report from the lobby names")
    arguments = parser.parse_args()
    folder = os.path.join("artifacts", "reports")
    if arguments.open:
        listed = fetched(arguments.server, f"api/games?over=false&page=1&pageSize={min(arguments.open, PAGE_SIZE)}")
        path = written(os.path.join(folder, "open.json"), listed)
        for game in listed["games"]:
            print(game["id"], json.dumps({key: value for key, value in game.items() if key != "id"})[:300])
        print(f"{len(listed['games'])} games not over written to {path}")
        return
    if arguments.reports or arguments.new:
        reports = fetched(arguments.server, "api/bug-reports")
        written(os.path.join(folder, "reports.json"), reports)
        for report in reports:
            if arguments.new and os.path.exists(os.path.join(folder, f"{report['id']}.report.json")):
                continue
            save_report(arguments.server, folder, report)
            print(f"report {report['id']} saved")
            time.sleep(PAUSE)
        return
    if arguments.report:
        save_report(arguments.server, folder, fetched(arguments.server, f"api/bug-reports/{arguments.report}"),
                    arguments.test_history)
        return
    if arguments.game:
        history = fetched(arguments.server, f"api/games/{arguments.game}/history")
        path = written(os.path.join(folder, arguments.game + ".json"), [history])
        print(f"{len(history['actions'])} actions written to {path}")
        if arguments.test_history:
            # a game the user names without a report (2026-12-27: "The game is finished; I don't have the id")
            kept = os.path.join(TEST_HISTORIES, arguments.game[:8] + ".json")
            with open(kept, "w", encoding="utf-8") as out:
                json.dump(history, out, separators=(",", ":"))
            print(f"  and for the bots' tests, to {kept}")
        return
    games = []
    for game_id in finished(arguments.server, arguments.most):
        try:
            games.append(fetched(arguments.server, f"api/games/{game_id}/history"))
        except urllib.error.HTTPError as error:
            print(f"game {game_id[:8]}: {error.code}, skipped")
        time.sleep(PAUSE)
    written(arguments.out, games)
    print(f"{len(games)} finished games written to {arguments.out}")


def finished(server, most):
    """The ids of the server's finished games, newest first, at most `most` of them (every one, if none)."""
    ids, page = [], 1
    while most is None or len(ids) < most:
        listed = fetched(server, f"api/games?over=true&page={page}&pageSize={PAGE_SIZE}")
        ids += [game["id"] for game in listed["games"]]
        if not listed["games"] or page * PAGE_SIZE >= listed["total"]:
            break
        page += 1
        time.sleep(PAUSE)
    return ids if most is None else ids[:most]


if __name__ == "__main__":
    main()
