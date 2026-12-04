import contextlib
import io
import sys
import importlib.util
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("review", Path(__file__).parents[1] / "github_app_review.py")
r = importlib.util.module_from_spec(spec)
spec.loader.exec_module(r)
HEAD, BASE = "a" * 40, "b" * 40
PR = {"number": 7, "state": "open", "draft": False, "user": {"login": "author"},
      "head": {"sha": HEAD}, "base": {"sha": BASE, "repo": {"full_name": r.REPO}}, "changed_files": 1}
PATCH = "@@ -1,2 +1,2 @@\n keep\n-old\n+new"
FILE = {"filename": "a.cs", "patch": PATCH, "additions": 1, "deletions": 1}
RAW = "diff --git a/a.cs b/a.cs\n--- a/a.cs\n+++ b/a.cs\n" + PATCH + "\n"


def approved(body="", state="APPROVED"):
    return {"id": 12, "user": {"login": r.BOT}, "state": state, "commit_id": HEAD,
            "body": body, "html_url": "https://github.com/example/pull/7#pullrequestreview-12"}


class ReviewTests(unittest.TestCase):
    def test_patch(self):
        self.assertEqual(r.patch_lines(PATCH), ({2}, {2}))
        with self.assertRaises(r.Stop):
            r.patch_lines(PATCH.rsplit("\n", 1)[0])

    def test_complete_diff(self):
        with patch.object(r, "pages", return_value=[FILE]), patch.object(r, "api", return_value=RAW), patch.object(r, "pull"):
            raw, coords = r.complete_diff("secret", 7, PR)
            self.assertEqual(raw, RAW)
            self.assertEqual(coords["a.cs"]["RIGHT"], {2})

    def test_incomplete_diff(self):
        for files in ([], [{**FILE, "patch": None}], [{**FILE, "additions": 2}]):
            with patch.object(r, "pages", return_value=files), self.assertRaises(r.Stop):
                r.complete_diff("secret", 7, PR)

    def test_raw_diff_truncated(self):
        with patch.object(r, "pages", return_value=[FILE]), patch.object(r, "api", return_value=RAW.rsplit("+new", 1)[0]), self.assertRaises(r.Stop):
            r.complete_diff("secret", 7, PR)

    def test_verdict_and_inline(self):
        finding = {"priority": "P2", "path": "a.cs", "line": 2, "body": "Bug and fix"}
        p = r.full_payload({"summary": "Static only", "findings": [finding]}, {"a.cs": {"RIGHT": {2}}}, HEAD, BASE)
        self.assertEqual(p["event"], "REQUEST_CHANGES")
        self.assertEqual(p["comments"][0]["line"], 2)
        p = r.full_payload({"summary": "Static only", "findings": [{**finding, "priority": "P3"}]}, {}, HEAD, BASE)
        self.assertEqual(p["event"], "APPROVE")
        self.assertEqual(p["comments"], [])
        with self.assertRaises(r.Stop):
            r.full_payload({"summary": "x", "findings": [{**finding, "priority": "P9"}]}, {}, HEAD, BASE)

    def test_p3_changed_line_is_summary_only(self):
        finding = {"priority": "P3", "path": "a.cs", "line": 2, "body": "Optional improvement"}
        p = r.full_payload({"summary": "Reviewed", "findings": [finding, finding]},
                           {"a.cs": {"RIGHT": {2}}}, HEAD, BASE)
        self.assertEqual(p["event"], "APPROVE")
        self.assertEqual(p["comments"], [])
        self.assertIn("Non-blocking suggestions", p["body"])
        self.assertIn(f"https://github.com/{r.REPO}/blob/{HEAD}/a.cs#L2", p["body"])
        self.assertEqual(p["body"].count("[P3] Optional improvement"), 1)

    def test_mixed_findings_only_blockers_are_inline(self):
        findings = [{"priority": priority, "path": "a.cs", "line": 2, "body": priority}
                    for priority in ("P0", "P1", "P2", "P3")]
        p = r.full_payload({"summary": "Reviewed", "findings": findings},
                           {"a.cs": {"RIGHT": {2}}}, HEAD, BASE)
        self.assertEqual(p["event"], "REQUEST_CHANGES")
        self.assertEqual([c["body"] for c in p["comments"]], ["[P0] P0", "[P1] P1", "[P2] P2"])
        self.assertIn("[P3] P3", p["body"])

    def test_p3_left_uses_pinned_comparison_not_base_blob(self):
        finding = {"priority": "P3", "path": "a.cs", "line": 2,
                   "side": "LEFT", "body": "Consider retaining this comment"}
        p = r.full_payload({"summary": "Reviewed", "findings": [finding]},
                           {"a.cs": {"LEFT": {2}}}, HEAD, BASE)
        self.assertEqual(p["event"], "APPROVE")
        self.assertEqual(p["comments"], [])
        self.assertIn(f"https://github.com/{r.REPO}/compare/{BASE}...{HEAD}", p["body"])
        self.assertNotIn(f"/blob/{BASE}/", p["body"])

    def test_p3_code_url_escapes_path(self):
        finding = {"priority": "P3", "path": "docs/Файл (1).md", "line": 42, "body": "Optional"}
        p = r.full_payload({"summary": "Reviewed", "findings": [finding]}, {}, HEAD, BASE)
        self.assertIn("/docs/%D0%A4%D0%B0%D0%B9%D0%BB%20%281%29.md?plain=1#L42", p["body"])
        self.assertEqual(p["comments"], [])

    def test_full_p3_publishes_one_approval_without_threads(self):
        finding = {"priority": "P3", "path": "a.cs", "line": 2, "body": "Optional"}
        data = {"summary": "Reviewed", "findings": [finding]}
        with patch.object(r, "pull", return_value=PR), patch.object(r, "reviews", return_value=[]), \
                patch.object(r, "complete_diff", return_value=(RAW, {"a.cs": {"RIGHT": {2}}})), \
                patch.object(r, "api", return_value=approved()) as api:
            result = r.publish("secret", 7, HEAD, BASE, "full", data)
            posts = [call for call in api.call_args_list if call.args[0] == "POST"]
            self.assertEqual(len(posts), 1)
            sent = posts[0].args[3]
            self.assertEqual(sent["commit_id"], HEAD)
            self.assertEqual(sent["event"], "APPROVE")
            self.assertEqual(sent["comments"], [])
            self.assertIn("Non-blocking suggestions", sent["body"])
            self.assertEqual(result["state"], "APPROVED")

    def test_pr_guards(self):
        for p in ({**PR, "number": 8}, {**PR, "state": "closed"}, {**PR, "draft": True},
                  {**PR, "user": {"login": r.BOT}}, {**PR, "head": {"sha": BASE}}):
            with patch.object(r, "api", return_value=p), self.assertRaises(r.Stop):
                r.pull("secret", 7, HEAD, BASE)

    def test_quick_block_and_duplicate(self):
        with patch.object(r, "pull", return_value=PR), patch.object(r, "reviews", return_value=[approved(state="CHANGES_REQUESTED")]), patch.object(r, "api") as api:
            with self.assertRaises(r.Stop):
                r.publish("secret", 7, HEAD, BASE, "quick")
            api.assert_not_called()
        with patch.object(r, "pull", return_value=PR), patch.object(r, "reviews", return_value=[approved()]), patch.object(r, "api") as api:
            self.assertTrue(r.publish("secret", 7, HEAD, BASE, "quick")["already_published"])
            api.assert_not_called()

    def test_quick_publish(self):
        with patch.object(r, "pull", return_value=PR), patch.object(r, "reviews", return_value=[]), patch.object(r, "api", return_value=approved()) as api, patch.object(r, "complete_diff") as diff:
            result = r.publish("secret", 7, HEAD, BASE, "quick")
            self.assertEqual(result["state"], "APPROVED")
            sent = api.call_args_list[0].args[3]
            self.assertEqual(sent["event"], "APPROVE")
            self.assertEqual(sent["commit_id"], HEAD)
            self.assertIn(r.QUICK, sent["body"])
            diff.assert_not_called()

    def test_approve_snapshots_current_revision(self):
        new_head = "c" * 40
        p = {**PR, "head": {"sha": new_head}}
        with patch.object(r, "pull", return_value=p), patch.object(r, "publish", return_value={"state": "APPROVED"}) as publish:
            self.assertEqual(r.approve("secret", 7)["state"], "APPROVED")
            publish.assert_called_once_with("secret", 7, new_head, BASE, "quick")

    def test_approve_stale_snapshot_stops_before_post(self):
        for changed in ({**PR, "head": {"sha": "c" * 40}},
                        {**PR, "base": {**PR["base"], "sha": "d" * 40}}):
            with self.subTest(changed=changed), patch.object(r, "api", side_effect=[PR, PR, changed]) as api, patch.object(r, "reviews", return_value=[]):
                with self.assertRaisesRegex(r.Stop, "SHA changed"):
                    r.approve("secret", 7)
                self.assertEqual([call.args[0] for call in api.call_args_list], ["GET", "GET", "GET"])

    def test_approve_after_dismissed_review(self):
        new_head = "c" * 40
        p = {**PR, "head": {"sha": new_head}}
        old = approved(state="DISMISSED")
        new = {**approved(), "commit_id": new_head}
        with patch.object(r, "pull", return_value=p), patch.object(r, "reviews", return_value=[old]), patch.object(r, "api", return_value=new) as api, patch.object(r, "complete_diff") as diff:
            self.assertEqual(r.approve("secret", 7)["commit_id"], new_head)
            self.assertEqual(api.call_args_list[0].args[3]["commit_id"], new_head)
            diff.assert_not_called()

    def test_approve_cli_requires_confirmation(self):
        argv = ["review", "--repo", r.REPO, "approve", "--pr", "7"]
        with patch.object(sys, "argv", argv), patch.object(r, "authenticate") as auth, contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as exc:
            r.main()
        self.assertEqual(exc.exception.code, 2)
        auth.assert_not_called()

    def test_approve_cli_uses_write_token(self):
        argv = ["review", "--repo", r.REPO, "approve", "--pr", "7", "--confirm-publish"]
        with patch.object(sys, "argv", argv), patch.object(r, "authenticate", return_value="secret") as auth, patch.object(r, "approve", return_value={"state": "APPROVED"}) as approve, contextlib.redirect_stdout(io.StringIO()):
            r.main()
            auth.assert_called_once_with(r.REPO, write=True)
            approve.assert_called_once_with("secret", 7)

    def test_uncertain_post(self):
        with patch.object(r, "pull", return_value=PR), patch.object(r, "reviews", return_value=[]), patch.object(r, "api", side_effect=r.Stop("network")) as api:
            with self.assertRaisesRegex(r.Stop, "not confirmed"):
                r.publish("secret", 7, HEAD, BASE, "quick")
            self.assertEqual(api.call_count, 1)

    def test_wrong_identity(self):
        with self.assertRaises(r.Stop):
            r.verify({**approved(), "user": {"login": "personal"}}, "APPROVED", HEAD)

    def test_wrong_repo_and_no_config(self):
        with patch.object(r, "config") as cfg:
            with self.assertRaises(r.Stop):
                r.authenticate("other/repo")
            cfg.assert_not_called()
        with tempfile.TemporaryDirectory() as tmp, patch.object(r, "CONFIG", Path(tmp)):
            with self.assertRaises(FileNotFoundError):
                r.config()

    def test_app_identity_failure_no_fallback(self):
        with patch.object(r, "config", return_value=(12, Path("key"))), patch.object(r.subprocess, "run") as sign, patch.object(r, "api", return_value={"id": 99, "slug": "other"}) as api:
            sign.return_value.returncode = 0
            sign.return_value.stdout = b"signature"
            with self.assertRaises(r.Stop):
                r.authenticate(r.REPO)
            self.assertEqual(api.call_count, 1)


if __name__ == "__main__":
    unittest.main()