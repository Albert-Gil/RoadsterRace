// PreToolUse hook: blocks push, release, publish and deploy commands however they are spelled.
// Permission deny rules miss forms such as `git -C . push`; this catches them.
// Exit 2 = block and tell Claude why. Any other failure lets the command through (the deny rules still apply).
let raw = "";
process.stdin.on("data", (d) => (raw += d));
process.stdin.on("end", () => {
  let cmd = "";
  try {
    cmd = String(JSON.parse(raw)?.tool_input?.command ?? "").toLowerCase();
  } catch {
    process.exit(0);
  }
  const banned = [
    /\bgit\b[^|;&\n]*\spush\b/, // any git push, including git -C . push
    /\bgit\b[^|;&\n]*\sreset\s+--hard\b/,
    /\bgit\b[^|;&\n]*\sclean\s+-\w*f/,
    /\bgh\s+(pr\s+merge|release)\b/,
    /\b(npm|pnpm|yarn)\s+publish\b/,
    /api\.render\.com\/deploy/, // Render deploy hooks
  ];
  if (banned.some((r) => r.test(cmd))) {
    console.error(
      "Blocked by RoadsterRace policy: push, release, publish and deploy are owner-only. " +
        "Commit locally, hand the commits to the owner, and write the handoff entry."
    );
    process.exit(2);
  }
  process.exit(0);
});
