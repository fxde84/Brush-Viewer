# Project rules for Git, GitHub and builds

**English** · [Deutsch](../AGENTS.md)

These rules apply to all project changes, including documentation and tests. Here, `main` means the default branch. For projects with a different default branch name, apply the same rules to that branch.

## Set up or take over a project

- At the start of a chat, read the project instructions and the existing handoff to identify the task, acceptance criteria and relevant test commands.
- Check whether the project directory is already a Git repository and which GitHub remote it uses. Continue using the existing repository. For a new project, initialize Git, add a short `README.md` and an appropriate `.gitignore`, and create the GitHub repository as private.
- For an empty repository, create the default branch with an initial commit, then protect it. Route every subsequent change to the default branch through a pull request (PR).
- When taking over an existing project, check its actual GitHub rules and workflows. Keep stricter approvals until Flo confirms a change. If a protection is technically unavailable, document which rule the agreed workflow enforces.

## Develop on a working branch

- Before making changes and again before merging, check local status, occupied worktrees and branches. Fetch the latest changes from GitHub. Start each new task on a descriptive working branch from the current default branch.
- Name working branches by purpose. Use `funktion/<thema>` for features, `fix/<thema>` for fixes and `doku/<thema>` for documentation. Choose a short, lowercase topic and separate words with hyphens. Keep assistant names out of public GitHub names and paths, including PR titles, new file and directory paths, and build artifact names.
- For concurrent chats, use a separate branch and Git worktree for each task. For compiled projects, use a separate build directory as well. Integrate contributions from other chats through Git and preserve other people’s local changes.
- Group related changes in clear commits. Track source code, documentation and reproducible test data. Exclude credentials, private user data and generated build output through `.gitignore`.
- Run the local smoke tests and the integration tests relevant to the change. Push the completed work to its branch on GitHub. If write access is unavailable, save the work in local commits and report the pending push.

## Pull requests and merges

- Require a PR for the default branch on GitHub with **zero required review approvals**. Block force pushes and deletion of the branch. Local work and work on the topic branch can continue while Flo decides on the PR.
- Explain briefly what Flo can check in the proposed PR, then ask for confirmation before opening it. This applies to drafts as well. A “yes” is enough. If Flo has already explicitly requested the PR, open it directly.
- “Yes, open the PR” authorizes opening it. “Check and merge if everything looks good” also authorizes merging. Before merging, check the current diff, test results, open review threads and mergeability. If the reviewed revision has changed, retest the affected parts.
- After merging, verify the commit on GitHub. Fast-forward the local default branch with `git pull --ff-only` if the working tree allows it. Give Flo the PR and the merged commit.

## Builds, downloads and publication

- Trigger the full GitHub build manually with `workflow_dispatch`. Go to **Actions → Build und Abnahme → Run workflow** (or the corresponding workflow for the project) and choose the intended branch. For post-merge acceptance, select the default branch and verify the commit used by the run.
- When acceptance testing is requested, monitor the run through completion. Report the result for each supported platform, such as Windows or Linux. For failures, link the affected job and identify the failed step.
- When a tested executable is requested, use the artifact from a successful run for the requested commit and platform. Before replacing a local installation or the EXE behind a shortcut, verify the target path and back up the previous version. Compare the installed file’s SHA-256 with that of the artifact’s executable.
- Obtain Flo’s explicit approval before making a repository public or publishing a release with downloads.

## FX Brush Viewer roadmap

- At the start of each chat, read the [current roadmap](roadmap.en.md) alongside the handoff. Check progress against the current default branch and work in progress. Include the current step, outstanding checks and next step in technical handoffs.
- Follow the roadmap’s order and acceptance criteria for development. The current roadmap takes precedence over older handoffs. Flo’s explicit changes take priority. Planning alone does not authorize further tasks, PRs, merges or releases.
- Update both language versions of the roadmap together when the plan or a milestone’s status changes. Distinguish implementation, passed tests and outstanding acceptance checks. Keep the sequence in the roadmap as the single source of truth.

## FX Brush Viewer specifics

- FX Brush Viewer is a portable Windows app built with WPF and .NET Framework 4.8. The repository is `fxde84/Brush-Viewer`, and its default branch is `main`. Flo has approved public visibility. The project uses the MIT license.
- In the relevant Windows worktree, build with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`. The output is `dist/FX Brush Viewer.exe`. The `tests/Test-*.ps1` scripts use the newly built EXE or compile the readers they test directly. The WebP test needs FFmpeg. [Build and test commands](../README.md#build-from-source)
- The full workflow is **Build und Abnahme** (build and acceptance testing) at `.github/workflows/build-abnahme.yml`. It builds and tests the selected commit on Windows. The artifact contains `FX-Brush-Viewer.exe`, `LICENSE.txt` and `SHA256SUMS.txt`. Use the verified EXE from the matching run for new GitHub releases.
- Git ignores local build output in `dist/`. Distribute verified Windows executables through the Actions artifact for the matching commit and through explicitly approved GitHub releases.
- Keep the main README in English and the full German version in `README.de.md`, with links between them. Provide release notes and public project documentation in both languages.
- Keep the German `website-karte.json` in the repository root in sync with the published tool. Update it when features, usage, requirements, screenshots, or release filenames change, in the same commit or before the release. Before every release, verify valid UTF-8 JSON with two-space indentation, all required fields (`name`, `kategorie`, `kurz`, `text`, `funktionen`, `downloads`), at most 180 characters for `kurz`, exactly one primary download, exactly one matching asset per download pattern (`*` represents the version), and all screenshot paths, including case. Leave checksums and license files out of the download list.
