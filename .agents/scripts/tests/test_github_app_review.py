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
        p = r.full_payload({"summary": "Static only", "findings": [finding]}, {"a.cs": {"RIGHT": {2}}})
        self.assertEqual(p["event"], "REQUEST_CHANGES")
        self.assertEqual(p["comments"][0]["line"], 2)
        p = r.full_payload({"summary": "Static only", "findings": [{**finding, "priority": "P3"}]}, {})
        self.assertEqual(p["event"], "APPROVE")
        self.assertEqual(p["comments"], [])
        with self.assertRaises(r.Stop):
            r.full_payload({"summary": "x", "findings": [{**finding, "priority": "P9"}]}, {})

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
