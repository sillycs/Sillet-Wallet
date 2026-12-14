import sys
import json

requestCounter = 0
waiting = {}


def send(message):
    sys.stdout.write(json.dumps(message) + "\n")
    sys.stdout.flush()


def ask(method, params, handler):
    global requestCounter
    requestCounter += 1
    waiting[requestCounter] = handler
    send({"type": "request", "id": requestCounter, "method": method, "params": params})


def draw(response):
    entries = response.get("result", [])
    sent = [entry for entry in entries if not entry["incoming"]]
    received = [entry for entry in entries if entry["incoming"]]
    perCoin = {}
    for entry in entries:
        perCoin[entry["symbol"]] = perCoin.get(entry["symbol"], 0) + 1
    topCoins = sorted(perCoin.items(), key=lambda pair: pair[1], reverse=True)[:5]
    send({
        "type": "render",
        "page": "main",
        "blocks": [
            {"type": "heading", "text": "Your last " + str(len(entries)) + " transfers"},
            {"type": "stats", "items": [
                {"label": "Transfers", "value": len(entries)},
                {"label": "Sent", "value": len(sent)},
                {"label": "Received", "value": len(received)},
            ]},
            {"type": "bars", "title": "Most used coins", "items": [
                {"label": coin, "value": count, "text": str(count)} for coin, count in topCoins
            ]},
            {"type": "heading", "text": "Latest"},
            {"type": "table", "columns": ["Time", "Coin", "Amount", "Direction"], "rows": [
                [entry["time"][:10], entry["symbol"], str(entry["amount"]), "in" if entry["incoming"] else "out"]
                for entry in entries[:8]
            ]},
            {"type": "buttons", "items": [{"id": "refresh", "label": "Refresh"}]},
        ],
    })


def refresh():
    ask("activity.list", {"limit": 200}, draw)


for line in sys.stdin:
    message = json.loads(line)
    kind = message.get("type")
    if kind == "open":
        refresh()
    elif kind == "click" and message.get("id") == "refresh":
        refresh()
        send({"type": "toast", "text": "Refreshed"})
    elif kind == "response":
        handler = waiting.pop(message.get("id"), None)
        if handler:
            handler(message)
    elif kind == "stop":
        break
