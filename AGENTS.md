# Repository rules for coding agents

These rules apply to everyone and every tool that edits this repository, including automated
coding agents. Read them before you commit.

## No tool or AI attribution

- Do not say that this project was made, written or assisted by an AI tool anywhere in the
  repository: not in code, comments, documentation, issues, pull requests or release notes.
- Commit messages must not mention AI assistants, AI tools, code generators or automation agents.
- Do not add attribution footers or trailers (for example "Generated with ..." or a
  "Co-Authored-By" line that names an AI tool) to any commit. Write commits as a normal developer
  would.
- Keep the author and committer of commits as the repository owner's Git identity.

## Commit style

Use short, focused commits in this form:

```
<type>(<scope>): <summary in the imperative mood>
```

Common types: `feat`, `fix`, `docs`, `test`, `refactor`, `chore`, `ci`.

Examples:

- `fix(app): keep the current archive when the window is closed mid-install`
- `feat(core): read FreeArc directory blocks compressed with LZMA`
- `docs: explain the CLS.ini memory tuning`

Add a blank line and a short paragraph that explains why when the summary is not enough by itself.

## Repository and remote flow

- This folder is the project's git repository; `main` is the release branch.
- Build with `dotnet build StreamInstall.sln -c Release` and test with
  `dotnet test tests/StreamInstall.Core.Tests/StreamInstall.Core.Tests.csproj -c Release`.
- Work is kept in this folder as a clean series of commits. When you are asked to push, replace
  the remote branch with this local history: `git push --force origin main` (override the old
  history, do not merge it). Do not push unless you are asked to.
- Never commit build output (`bin`, `obj`, `publish`), test game files or personal paths.
