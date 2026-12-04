# Local GitHub App pull request reviews

ShaCall-Squad-Agent is installed only where authorized. The Daycord publisher is intentionally restricted to `PrIIIcKoLyAZZZ/Daycord`. GitHub App settings: webhook/OAuth not required, repository Pull requests **Read and write**, Metadata read, Contents **Read and write** on the installed app (required in Daycord for GitHub to count the bot approval); Actions/Checks read only if needed. The publisher still requests only Pull requests read/write in its temporary token. No administration or bypass permission. Contents write expands the app private key’s potential privileges; restrict installations and protect the key. Review events do not guarantee branch protection will count the approval as an independent required review.

## Local configuration

Requires Python 3 and OpenSSL; no packages or `gh auth login` required. In `~/.config/shacall-squad-agent/` (mode 700), place `private-key.pem` and `config.json` (both mode 600), owned by the current user. JSON format: `{"app_id": 123456, "app_slug": "shacall-squad-agent", "private_key": "private-key.pem"}`; replace the example ID. Do not upload or print key contents. The client signs a short JWT and mints a repository-scoped installation token per command, with Pull requests read or write only. Tokens remain in process memory. Rotate keys in the GitHub App settings; install the replacement file with mode 600, run check, then revoke the old key. Treat suspected exposure as a reason to revoke promptly.

## Commands

Run in the **trusted accepted base checkout**, not a PR-controlled checkout. The first implementation must be inspected by the maintainer before it becomes trusted. Prefix each command with `python3 .agents/scripts/github_app_review.py --repo PrIIIcKoLyAZZZ/Daycord`.

- `check`: read-only app/installation/repository validation; verifies installation permission, does not submit a review.
- `inspect --pr NUMBER`: metadata, full head/base SHAs and existing bot review states. Add `--with-description` for full review.
- `diff --pr NUMBER --head HEAD_SHA --base BASE_SHA`: validated text diff. Missing patches, binary files, rename-only/mode-only diffs, pagination or response limits stop this operation. Do not approve such changes automatically with this version.
- `approve --pr NUMBER --confirm-publish`: explicit maintainer approval of the current revision without independent review. Automatically captures current head/base SHAs and stops if they change; never retries a new revision automatically.
- `publish --pr NUMBER --head HEAD_SHA --base BASE_SHA --mode quick --confirm-publish`: same approval, pinned to explicitly supplied SHAs.
- `publish --pr NUMBER --head HEAD_SHA --base BASE_SHA --mode full --confirm-publish`: read a JSON review from stdin. Example: `{"summary":"Static review of the published diff. Tests not run.","findings":[]}`. Each finding has `priority`, `path`, `line`, `side` (optional, defaults to RIGHT) and `body` (impact and suggested fix). Use a protected temporary input file. P0–P2 trigger REQUEST_CHANGES; otherwise APPROVE. All findings appear in the review body. Only P0–P2 on valid changed lines get inline comments. P3 is optional and appears only in the `Non-blocking suggestions` section, with a code permalink pinned to the reviewed head for RIGHT or a pinned comparison link for LEFT (old diff coordinates are not necessarily lines in the base tip). No extra comments or threads are created for P3; P3-only completed reviews still approve. A hidden payload marker helps detect duplicates.

Use `$daycord-pr-approve PR #NUMBER — approve without independent review and publish` or `$daycord-pr-review PR #NUMBER — review and publish the verdict`. The user may request analysis only; do not publish without explicit authorization. Use a fresh session in the accepted base checkout. Never execute untrusted PR code while credentials are accessible. Read exact commit contents with Git, without checkout. No merge or push functionality exists.

## Troubleshooting and limits

HTTP 401: verify the App ID, private key, and local clock. HTTP 403/404: verify installation, selected repository and permissions. HTTP 422: inspect the PR/review state and payload; never blindly retry. An ambiguous POST triggers one read-back search for its marker. If publication or revision is uncertain, inspect GitHub before retrying. Do not run concurrent publishers for the same PR; pre/post SHA checks cannot make the remote publication atomic. Use branch protection to dismiss stale approvals where appropriate. A successful `check` proves read access, not actual write execution; verify a real review on a dedicated test PR after maintainer approval. Mock tests do not establish live API compatibility or code-review correctness.
