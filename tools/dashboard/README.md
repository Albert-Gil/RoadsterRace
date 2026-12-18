# Local project dashboard

From the repository root, run `node tools/dashboard/server.mjs` and open <http://127.0.0.1:4178>. Node 22.12 or later is required. Set `ROADSTER_DASHBOARD_PORT` before starting to choose another port. Stop with Ctrl+C in the terminal.

The Refresh dashboard button rereads the local handoff, roadmap, migration plan, issue register and review, and requests public open issues and pull requests from GitHub. It never fetches Git, changes a turn, edits project documents, commits or pushes. The last successful GitHub response is stored under the operating-system temporary directory in `roadsterrace-dashboard/github.json`; if GitHub fails it is displayed as potentially stale with the original timestamp. A local file read error is shown separately. GitHub API rate limits and network access may prevent updates.

Source links show local source text. The queue's role/model preferences come from the project, and the dashboard's sequential next-action guidance is advisory. Dependencies and acceptance details must be checked in the linked plans; the dashboard does not infer a percentage, approval, closed finding, or parallel-writing permission. Review findings shown are the specifically indexed GAME-06.5 review; consult the review index and plans for all other findings and dispositions. GitHub requests use the public API first, with the read-only authenticated GitHub CLI as a fallback if available; visibility follows that authentication. The server binds to loopback and is intended for use on the same computer, not as a network service.

Run focused checks with `node --test tools/dashboard/data.test.mjs`.
