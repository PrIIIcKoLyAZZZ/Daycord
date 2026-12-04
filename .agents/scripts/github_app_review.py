#!/usr/bin/env python3
"""Local, Daycord-only GitHub App review client. Run trusted copies only."""
import argparse
import base64
import hashlib
import http.client
import json
import os
import re
import stat
import subprocess
import sys
import time
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import quote
from urllib.request import HTTPRedirectHandler, Request, build_opener

REPO = "PrIIIcKoLyAZZZ/Daycord"
SLUG = "shacall-squad-agent"
BOT = SLUG + "[bot]"
CONFIG = Path.home() / ".config/shacall-squad-agent"
API = "https://api.github.com"
VERSION = "2026-03-10"
QUICK = "Approved at the repository maintainer's explicit request.\n\nMode: Quick Approve. No independent code review was performed."
MAX_BYTES = 16 * 1024 * 1024
SHA = re.compile(r"[0-9a-f]{40}")


class Stop(Exception):
    pass


def require(ok, message):
    if not ok:
        raise Stop(message)


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def api(method, path, token, data=None, accept="application/vnd.github+json"):
    request = Request(API + path, method=method, headers={
        "Accept": accept, "Authorization": "Bearer " + token,
        "X-GitHub-Api-Version": VERSION, "User-Agent": "Daycord-Review",
        "Content-Type": "application/json",
    }, data=None if data is None else json.dumps(data).encode())
    try:
        with build_opener(NoRedirect()).open(request, timeout=30) as response:
            raw = response.read(MAX_BYTES + 1)
        require(len(raw) <= MAX_BYTES, "API response exceeds safety limit")
        return json.loads(raw) if accept.endswith("+json") else raw.decode("utf-8")
    except HTTPError as exc:
        raise Stop(f"GitHub HTTP {exc.code} ({method}); response withheld") from None
    except (URLError, OSError, ValueError, http.client.HTTPException):
        raise Stop(f"GitHub {method} failed; response withheld") from None


def private(path, directory=False):
    info = path.lstat()
    require((stat.S_ISDIR(info.st_mode) if directory else stat.S_ISREG(info.st_mode))
            and info.st_uid == os.getuid() and not info.st_mode & 0o077,
            "Credential directory/files must be owned by you and private (700/600)")


def config():
    private(CONFIG, directory=True)
    private(CONFIG / "config.json")
    cfg = json.loads((CONFIG / "config.json").read_text())
    require(isinstance(cfg, dict) and type(cfg.get("app_id")) is int
            and cfg["app_id"] > 0 and cfg.get("app_slug") == SLUG
            and cfg.get("private_key") == "private-key.pem", "Invalid local app configuration")
    key = CONFIG / "private-key.pem"
    private(key)
    return cfg["app_id"], key


def b64(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=")


def authenticate(repo, write=False):
    require(repo.lower() == REPO.lower(), "Repository not allowed")
    app_id, key = config()
    now = int(time.time())
    payload = b64(json.dumps({"alg": "RS256", "typ": "JWT"}).encode()) + b"." + b64(
        json.dumps({"iat": now - 60, "exp": now + 540, "iss": str(app_id)}).encode())
    signed = subprocess.run(["openssl", "dgst", "-sha256", "-sign", str(key)],
                            input=payload, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                            timeout=15, check=False)
    require(signed.returncode == 0 and signed.stdout, "OpenSSL signing failed")
    jwt = (payload + b"." + b64(signed.stdout)).decode("ascii")
    app = api("GET", "/app", jwt)
    require(app.get("id") == app_id and app.get("slug") == SLUG, "Unexpected GitHub App")
    install = api("GET", f"/repos/{REPO}/installation", jwt)
    require(install.get("app_id") == app_id and not install.get("suspended_at")
            and type(install.get("id")) is int, "Unexpected or suspended installation")
    require(install.get("permissions", {}).get("pull_requests") == "write",
            "Installation lacks Pull requests: Read and write")
    level = "write" if write else "read"
    grant = api("POST", f"/app/installations/{install['id']}/access_tokens", jwt, {
        "repositories": [REPO.split("/")[1]], "permissions": {"pull_requests": level},
    })
    perms = grant.get("permissions", {})
    require(perms.get("pull_requests") == level
            and all(v != "write" or k == "pull_requests" and write for k, v in perms.items()),
            "Installation token permissions do not match request")
    token = grant.get("token")
    require(isinstance(token, str) and bool(token), "Installation token missing")
    target = api("GET", f"/repos/{REPO}", token)
    require(target.get("full_name", "").lower() == REPO.lower(), "Unexpected repository")
    return token


def endpoint(pr):
    require(type(pr) is int and pr > 0, "Invalid PR number")
    return f"/repos/{REPO}/pulls/{pr}"


def pull(token, pr, head=None, base=None):
    p = api("GET", endpoint(pr), token)
    require(p.get("number") == pr and p["base"]["repo"]["full_name"].lower() == REPO.lower(),
            "Unexpected PR identity")
    require(p.get("state") == "open" and p.get("draft") is False, "PR is closed or draft")
    require(p["user"]["login"].lower() != BOT, "Cannot review own PR")
    for key, expected in (("head", head), ("base", base)):
        actual = p[key]["sha"]
        require(SHA.fullmatch(actual) and (expected is None or actual == expected),
                f"PR {key} SHA changed or invalid")
    return p


def pages(token, path, max_pages=30):
    result = []
    for n in range(1, max_pages + 1):
        batch = api("GET", f"{path}?per_page=100&page={n}", token)
        require(isinstance(batch, list) and len(batch) <= 100, "Invalid paginated response")
        result.extend(batch)
        if len(batch) < 100:
            return result
    raise Stop("Pagination limit reached; review incomplete")


def reviews(token, pr):
    return [r for r in pages(token, endpoint(pr) + "/reviews")
            if (r.get("user") or {}).get("login", "").lower() == BOT]


def summary(r):
    return {"id": r.get("id"), "author": (r.get("user") or {}).get("login"),
            "state": r.get("state"), "commit_id": r.get("commit_id"), "url": r.get("html_url")}


def latest_decisive(items):
    return next((r for r in reversed(items)
                 if r.get("state") in {"APPROVED", "CHANGES_REQUESTED"}), None)


HUNK = re.compile(r"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@")


def patch_lines(patch):
    """Return added/deleted line coordinates; reject incomplete hunks."""
    added, deleted = set(), set()
    old = new = left = right = 0
    active = False
    for line in patch.split("\n"):
        if line.startswith("@@ "):
            require(not active or (left == right == 0), "Incomplete diff hunk")
            m = HUNK.match(line)
            require(m is not None, "Invalid diff hunk")
            old, new = int(m[1]), int(m[3])
            left, right = int(m[2] or 1), int(m[4] or 1)
            active = True
        elif line.startswith("\\ No newline at end of file") or line == "":
            continue
        else:
            require(active, "Unexpected patch content")
            if line[0] == "+":
                added.add(new); new += 1; right -= 1
            elif line[0] == "-":
                deleted.add(old); old += 1; left -= 1
            elif line[0] == " ":
                old += 1; new += 1; left -= 1; right -= 1
            else:
                raise Stop("Unexpected diff line")
            require(left >= 0 and right >= 0, "Invalid diff hunk length")
    require(active and left == right == 0, "Incomplete or empty patch")
    return added, deleted


def complete_diff(token, pr, p):
    files = pages(token, endpoint(pr) + "/files")
    require(len(files) == p.get("changed_files") and len(files) > 0, "Incomplete file list")
    coords = {}
    for f in files:
        path = f["filename"]
        require(path not in coords and isinstance(f.get("patch"), str),
                "Missing patch (binary, rename-only or truncated diff); review manually")
        a, d = patch_lines(f["patch"])
        require(len(a) == f["additions"] and len(d) == f["deletions"], "Truncated file patch")
        coords[path] = {"RIGHT": a, "LEFT": d}
    raw = api("GET", endpoint(pr), token, accept="application/vnd.github.v3.diff")
    require(len(re.findall(r"^diff --git ", raw, re.M)) == len(files), "Incomplete raw diff")
    require(not re.search(r"^(Binary files |GIT binary patch)", raw, re.M), "Binary diff unsupported")
    # Count raw hunk lines as a second check against GitHub's file metadata.
    raw_a = raw_d = 0
    for part in re.split(r"(?m)^diff --git ", raw)[1:]:
        start = re.search(r"(?m)^@@ ", part)
        require(start is not None, "Raw diff lacks a text hunk")
        a, d = patch_lines(part[start.start():])
        raw_a += len(a); raw_d += len(d)
    require(raw_a == sum(f["additions"] for f in files)
            and raw_d == sum(f["deletions"] for f in files), "Raw diff count mismatch")
    pull(token, pr, p["head"]["sha"], p["base"]["sha"])
    return raw, coords


def finding_reference(path, line, side, head, base):
    """Use a fixed revision, not a moving branch or an inline thread."""
    if side == "LEFT":
        # GitHub PR diffs are three-dot comparisons: the old line belongs
        # to the merge base, not necessarily the base branch's current tip.
        # Link to the exact comparison rather than guessing a blob/line URL.
        url = f"https://github.com/{REPO}/compare/{base}...{head}"
        return f"{path}:{line} (LEFT; [reviewed comparison]({url}))"
    encoded = quote(path, safe="/")
    plain = "?plain=1" if path.lower().endswith((".md", ".markdown")) else ""
    url = f"https://github.com/{REPO}/blob/{head}/{encoded}{plain}#L{line}"
    return f"{path}:{line} (RIGHT; [view code]({url}))"


def full_payload(data, coords, head, base):
    require(isinstance(data, dict) and isinstance(data.get("summary"), str)
            and data["summary"].strip() and isinstance(data.get("findings"), list), "Invalid review JSON")
    findings = data["findings"]
    require(len(findings) <= 50, "Too many findings")
    blocking = False
    body = "Mode: Full Code Review (AI-assisted).\n\n" + data["summary"].strip()
    comments = []
    suggestions = []
    seen = set()
    for f in findings:
        require(isinstance(f, dict) and f.get("priority") in {"P0", "P1", "P2", "P3"}
                and isinstance(f.get("path"), str) and type(f.get("line")) is int and f["line"] > 0
                and f.get("side", "RIGHT") in {"RIGHT", "LEFT"}
                and isinstance(f.get("body"), str) and bool(f["body"].strip()), "Invalid finding")
        priority, path, line, side = f["priority"], f["path"], f["line"], f.get("side", "RIGHT")
        text = f"[{priority}] {f['body'].strip()}"
        key = (path, line, side, text)
        if key in seen:
            continue
        seen.add(key)
        if priority == "P3":
            reference = finding_reference(path, line, side, head, base)
            suggestions.append(f"- {reference} — {text}")
            continue
        blocking = True
        body += f"\n\n- {path}:{line} ({side}) — {text}"
        if line in coords.get(path, {}).get(side, set()):
            comments.append({"path": path, "line": line, "side": side, "body": text})
    if suggestions:
        body += "\n\n### Non-blocking suggestions\n\nOptional improvements; no changes required for these items.\n\n"
        body += "\n".join(suggestions)
    event = "REQUEST_CHANGES" if blocking else "APPROVE"
    return {"event": event, "body": body, "comments": comments}


def verify(r, expected, head):
    require((r.get("user") or {}).get("login", "").lower() == BOT
            and r.get("state") == expected and r.get("commit_id") == head
            and type(r.get("id")) is int, "Unexpected review result; inspect GitHub before retrying")
    return summary(r)


def publish(token, pr, head, base, mode, data=None):
    p = pull(token, pr, head, base)
    require(mode in {"quick", "full"}, "Invalid review mode")
    if mode == "quick":
        require(data is None, "Quick mode does not accept review data")
        payload = {"event": "APPROVE", "body": QUICK}
    else:
        _, coords = complete_diff(token, pr, p)
        payload = full_payload(data, coords, head, base)
    payload["commit_id"] = head
    marker = hashlib.sha256(json.dumps([REPO, pr, mode, base, payload], sort_keys=True).encode()).hexdigest()
    marker = f"<!-- daycord-review:{marker} -->"
    payload["body"] += "\n\n" + marker
    require(len(payload["body"].encode()) <= 60000, "Review body too long")
    expected = "APPROVED" if payload["event"] == "APPROVE" else "CHANGES_REQUESTED"
    prior = reviews(token, pr)
    require(not any(r.get("state") == "PENDING" for r in prior), "Pending bot review exists; inspect GitHub")
    last = latest_decisive(prior)
    if mode == "quick" and last:
        require(last["state"] != "CHANGES_REQUESTED", "Blocking bot review exists; use Full Review")
        if last["commit_id"] == head:
            return {"already_published": True, **verify(last, expected, head)}
    if last and marker in (last.get("body") or ""):
        return {"already_published": True, **verify(last, expected, head)}
    pull(token, pr, head, base)
    try:
        result = api("POST", endpoint(pr) + "/reviews", token, payload)
    except Stop:
        # Never blindly retry a POST. Look for its stable marker once.
        try:
            result = next((r for r in reversed(reviews(token, pr))
                           if marker in (r.get("body") or "")), None)
        except Stop:
            result = None
        require(result is not None, "Publication not confirmed; inspect GitHub before any retry")
    verified = verify(result, expected, head)
    try:
        saved = api("GET", endpoint(pr) + f"/reviews/{verified['id']}", token)
        verified = verify(saved, expected, head)
    except Stop:
        return {**verified, "warning": "Review returned by GitHub; independent read-back failed"}
    try:
        pull(token, pr, head, base)
    except Stop:
        return {**verified, "warning": "Review exists, but current PR revision could not be confirmed"}
    return verified


def approve(token, pr):
    """Snapshot the current revision, then use the existing Quick Approve guards."""
    p = pull(token, pr)
    return publish(token, pr, p["head"]["sha"], p["base"]["sha"], "quick")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", required=True)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("check")
    for name in ("inspect", "diff", "publish", "approve"):
        command = commands.add_parser(name)
        command.add_argument("--pr", required=True, type=int)
        if name == "inspect":
            command.add_argument("--with-description", action="store_true")
        if name in {"diff", "publish"}:
            command.add_argument("--head", required=True)
            command.add_argument("--base", required=True)
        if name == "publish":
            command.add_argument("--mode", required=True, choices=["quick", "full"])
        if name in {"publish", "approve"}:
            command.add_argument("--confirm-publish", required=True, action="store_true")
    args = parser.parse_args()
    if args.command in {"diff", "publish"}:
        require(SHA.fullmatch(args.head) and SHA.fullmatch(args.base), "Expected full commit SHAs")
    token = authenticate(args.repo, write=args.command in {"publish", "approve"})
    if args.command == "check":
        result = {"repository": REPO, "app": SLUG, "expected_reviewer": BOT, "access": "read"}
    elif args.command == "inspect":
        p = pull(token, args.pr)
        result = {"pr": args.pr, "title": p["title"],
                  "author": p["user"]["login"], "base_ref": p["base"]["ref"],
                  "head": p["head"]["sha"], "base": p["base"]["sha"],
                  "changed_files": p["changed_files"], "bot_reviews": [summary(r) for r in reviews(token, args.pr)]}
        if args.with_description:
            result["description"] = p.get("body")
    elif args.command == "diff":
        p = pull(token, args.pr, args.head, args.base)
        raw, _ = complete_diff(token, args.pr, p)
        print(raw, end="")
        return
    elif args.command == "approve":
        result = approve(token, args.pr)
    else:
        data = None
        if args.mode == "full":
            raw = sys.stdin.read(100001)
            require(len(raw) <= 100000, "Review JSON too large")
            data = json.loads(raw)
        result = publish(token, args.pr, args.head, args.base, args.mode, data)
    print(json.dumps(result, indent=2, ensure_ascii=False))


if __name__ == "__main__":
    try:
        main()
    except Stop as exc:
        print(f"Stopped: {exc}", file=sys.stderr)
        sys.exit(1)
    except (OSError, ValueError, KeyError, TypeError, AttributeError, subprocess.SubprocessError):
        print("Stopped: invalid input, configuration or API response; details withheld", file=sys.stderr)
        sys.exit(1)