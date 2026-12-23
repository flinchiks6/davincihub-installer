#!/usr/bin/env python3
"""Publishes a text file as the output of a GitHub check run, so results can be read through the REST API."""
import json, os, sys, urllib.request

name, path, conclusion = sys.argv[1], sys.argv[2], (sys.argv[3] if len(sys.argv) > 3 else "neutral")
text = open(path, encoding="utf-8", errors="replace").read()[-60000:]
body = {
    "name": name,
    "head_sha": os.environ.get("HEAD_SHA") or os.environ["GITHUB_SHA"],
    "status": "completed",
    "conclusion": conclusion,
    "output": {"title": name, "summary": "Automated report", "text": "```\n" + text + "\n```"},
}
req = urllib.request.Request(
    f"https://api.github.com/repos/{os.environ['GITHUB_REPOSITORY']}/check-runs",
    data=json.dumps(body).encode(),
    headers={"Authorization": f"Bearer {os.environ['GITHUB_TOKEN']}", "Accept": "application/vnd.github+json"},
)
print(urllib.request.urlopen(req).status)
