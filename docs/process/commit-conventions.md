# Commit conventions

The curator prepares verified local commits by intent. Check `git branch --show-current` and `git status --short --branch` first. On main, require explicit authorization in the current session. On another branch, finish verified, versionable work with a local commit. Leave unrelated edits intact.

## Message

Use a literal emoji, an English imperative verb and a short context. Follow the format `<emoji> <verb> <outcome>: <context>` with no final period. Use ✨ for a feature, 🐛 for a fix, ♻️ for a refactor, 🔧 for tooling, 📝 for documentation, ✅ for tests, ⬆️ for dependency upgrades, 🚚 for moves, 🔐 for access control and 🕸️ for graph tooling.

Write the body in English after a blank line. Wrap body lines at 76 columns. Use these headings in order, omitting empty sections. Always include the last one.

- `### ✅ New features` for user-facing behavior.
- `### 💡 Architecture improvements` for structure and rationale.
- `### 🧼 Best practices & validations` for each relevant check and its observed result.
- `### 🔐 Security & Access Control` for access changes.
- `### 🚀 Outcome` for the resulting state and remaining work.

Keep attribution trailers, issue references, private data and secrets out of messages. Report tests accurately. Distinguish automated checks from testing on a physical desktop.

## Curating

1. Inventory staged, unstaged and untracked files. Separate independent work. If unrelated edits share a file, inspect the hunks before staging.
2. Stage explicit file names only. Read `git diff --cached` and check `git diff --cached --check` and `git diff --check`. Keep artifacts and graphify-out local.
3. Write the message under the ignored artifacts directory in UTF-8. Use `git commit -F <file> --cleanup=whitespace` so the headings survive.
4. Verify `git log -1 --format=%B` and the final status. Use a follow-up commit for a correction. Report unrelated work left untouched.

The curator makes no remote, branch, tag, hook or Git configuration changes. Do not rewrite history, discard changes or stash work. Publishing is a separate action requiring the owner's request.
