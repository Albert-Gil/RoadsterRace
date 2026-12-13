// PreToolUse hook: blocks push, release, publish and deploy commands however they are spelled.
// Permission deny rules miss forms such as `git -C . push`; this catches them.
// Exit 2 = block and tell Claude why. Any other failure lets the command through (the deny rules still apply).
//
// TOOL-02 (owner, 2026-12-13): exactly one push form is allowed: `git push origin main`, optionally
// `git -C <path> push origin main`. Every other push form (force, delete, tags, other branches, refspecs,
// --all, --mirror, --no-verify, -c config overrides) stays blocked. A push to main deploys GitHub Pages
// (and Render for server/ changes): see docs/plans/pending/git-push-permission.md.
let raw = "";
process.stdin.on("data", (d) => (raw += d));
process.stdin.on("end", () => {
  let original = "";
  try {
    original = String(JSON.parse(raw)?.tool_input?.command ?? "");
  } catch {
    process.exit(0);
  }
  const cmd = original.toLowerCase();

  // Every `git ... push ...` up to the next separator must be the one allowed form.
  const allowedPush = /^git(\s+-C\s+[\w./\\:~-]+)?\s+push\s+origin\s+main$/;
  const pushes = [...cmd.replace(/\d?>&\d/g, " ").matchAll(/\bgit\b[^|;&\n]*\spush\b[^|;&\n]*/g)];
  const badPush = pushes.some((m) => {
    const text = original.replace(/\d?>&\d/g, " ").slice(m.index, m.index + m[0].length).trim();
    return !allowedPush.test(text);
  });

  const banned = [
    /\bgit\b[^|;&\n]*\sreset\s+--hard\b/,
    /\bgit\b[^|;&\n]*\sclean\s+-\w*f/,
    /\bgh\s+(pr\s+merge|release)\b/,
    /\b(npm|pnpm|yarn)\s+publish\b/,
    /api\.render\.com\/deploy/, // Render deploy hooks
  ];

  if (badPush) {
    console.error(
      "Blocked by RoadsterRace policy: the only push allowed is `git push origin main` " +
        "(optionally `git -C <path> push origin main`). Force, delete, tag, other-branch and refspec pushes are owner-only."
    );
    process.exit(2);
  }
  if (banned.some((r) => r.test(cmd))) {
    console.error(
      "Blocked by RoadsterRace policy: release, publish, deploy, hard reset and clean are owner-only. " +
        "Commit locally, hand the commits to the owner, and write the handoff entry."
    );
    process.exit(2);
  }
  process.exit(0);
});
