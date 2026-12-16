# Unity agent plugin, Unity CLI, and agent-to-editor verification

Research for plan sections 4.1, 5.1, 5.2, and M0.02. Primary sources only.
Retrieved 2026-12-16T03:18Z.

Sources used (all fetched on 2026-12-16):

- Repo: https://github.com/Unity-Technologies/unity-agent-plugin (default branch `main`, HEAD `fa46de8591a2`, 2026-12-03)
  - Full README: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md
  - Root README pointer: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/README.md
  - Plugin metadata: https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/plugin.json
  - Manifests: https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/.claude-plugin/plugin.json , https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/.codex-plugin/plugin.json , https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/.antigravity-plugin/plugin.json , https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/.agents/plugins/marketplace.json
  - Hooks/rules: https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/hooks/hooks.json , https://raw.githubusercontent.com/Unity-Technologies/unity-agent-plugin/main/rules/AGENTS.md
  - Skill files: https://github.com/Unity-Technologies/unity-agent-plugin/tree/main/skills/using-unity (including `skills/using-unity/references/unity-cli/unity-cli.md` and `references/unity-pipeline/`)
  - Tree API: https://api.github.com/repos/Unity-Technologies/unity-agent-plugin/git/trees/main?recursive=1
  - Releases API: https://api.github.com/repos/Unity-Technologies/unity-agent-plugin/releases
  - Repo docs/skills snapshots (same pinned skill set): https://github.com/Unity-Technologies/skills
- Unity CLI vs legacy MCP: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli
- Unity CLI install/use: https://docs.unity.com/en-us/unity-cli/use-unity-cli
- Unity CLI intro: https://docs.unity.com/en-us/unity-cli
- Unity CLI reference: https://docs.unity.com/en-us/unity-cli/reference
- Unity Pipeline package: https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package
- Unity CLI security: https://docs.unity.com/en-us/unity-cli/unity-cli-security
- Editor/project reference: https://docs.unity.com/en-us/unity-cli/reference/editor-project-commands
- Account/license reference: https://docs.unity.com/en-us/unity-cli/reference/accounts-licenses-cloud-commands
- Unity plugin docs: https://docs.unity.com/en-us/ai/unity-plugin/about-unity-plugin
  - Claude Code: https://docs.unity.com/en-us/ai/unity-plugin/claude-code
  - Codex: https://docs.unity.com/en-us/ai/unity-plugin/codex
  - Grok: https://docs.unity.com/en-us/ai/unity-plugin/grok
  - Antigravity: https://docs.unity.com/en-us/ai/unity-plugin/antigravity
- Unity licensing overview (6.7 manual): https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/licenses-and-activation/license-overview
- Pi skills search paths (local Pi documentation): `/Users/arif/.pi-bolt/npm/1.4.9/pi-bolt-darwin-arm64/docs/skills.md`

---

# Verified from official source

## 1. Official Unity agent plugin (`Unity-Technologies/unity-agent-plugin`)

### 1.1 What the repo is

- Repo description: "Unity plugin for third-party agent platforms" (GitHub API repo metadata).
- Package metadata: name `unity`, version `0.1.10-beta`, license `LicenseRef-Unity-Companion-License`, repository `Unity-Technologies/unity-agent-plugin` (`plugin.json`, `.claude-plugin/plugin.json`, `.codex-plugin/plugin.json`, `.antigravity-plugin/plugin.json`).
- Latest release: **v0.1.10-beta**, published 2026-11-16T22:03:25Z. Release notes state: the plugin installs one skill, `using-unity`, an index of all 35 Unity skills; new skills include `build-multiplayer-game`, `create-xr`, `fix-3d-physics-collisions`, `localize-unity-project`, `unity-pipeline`. Source: https://api.github.com/repos/Unity-Technologies/unity-agent-plugin/releases and https://github.com/Unity-Technologies/unity-agent-plugin/releases/tag/v0.1.10-beta
- Repo tree contains no standalone `install.sh`/installer script. It has:
  - client manifests: `.claude-plugin/`, `.codex-plugin/`, `.antigravity-plugin/`, `.agents/plugins/marketplace.json`, `plugin.json`
  - `hooks/hooks.json`, `rules/AGENTS.md`, `com.github.copilot/rules/unity.mdc`
  - `skills/using-unity/` with `SKILL.md` and `references/` (35 skills; includes `references/unity-cli/` and `references/unity-pipeline/`)
  - build/validation scripts only: `scripts/build-codex-zip.mts`, `scripts/sync-manifests.mts`, `scripts/check-skill-frontmatter.mjs`, `scripts/plugin-metadata.json`
  - CI: `.github/workflows/validate-manifests.yml`, `.github/workflows/validate-skills.yml`
  Source: https://api.github.com/repos/Unity-Technologies/unity-agent-plugin/git/trees/main?recursive=1
- Root `README.md` only points to the full README: "Install steps and usage are in the [full README](https://github.com/Unity-Technologies/unity-agent-plugin#readme)." The full README lives at `.github/README.md`.

### 1.2 Supported coding-agent clients

Exact list from the full README:

> Available for **Claude Code**, **Codex**, **Grok**, **Antigravity**, and **GitHub Copilot CLI**.

Source: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md

Notes:
- **pi is not a listed client.** No `pi` marketplace/plugin command appears in the plugin README, the Unity docs pages, or the Unity CLI skill client list.
- Unity CLI's own `unity setup` subcommands wrap the same clients: `all`, `antigravity`, `claude`, `codex`, `copilot`, `grok`, `opencode`, `qwen`, `vscode` (verified from local `unity setup --help`, CLI 1.3.0; also documented in https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md).
- `unity skill install --list` names supported skill clients: `claude-code`, `claude-desktop`, `grok`, `cursor`, `windsurf`, `vscode`, `cline`, `codex`, `opencode`, `antigravity`, `qwen` (source: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md).

### 1.3 Prerequisites

| Requirement | Exact statement | Source |
|---|---|---|
| Unity version | "Works with: Unity 6+." | https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md |
| Unity version (docs) | "Unity's plugin works with Unity 6.0 or later." Also: "This isn't a Unity Asset Store plugin or package and you can't install it through the Package Manager." | https://docs.unity.com/en-us/ai/unity-plugin/about-unity-plugin |
| Driving the running Editor | Needs Unity CLI + `com.unity.pipeline` package in the project + Editor open. "Requires the project's `com.unity.pipeline` package (Unity 6.0+)". | https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/using-unity/references/unity-cli/unity-cli.md ; https://docs.unity.com/en-us/ai/unity-plugin/claude-code (Troubleshooting "Skills don't execute Unity Editor commands") |
| Pipeline package prerequisites | "Install the Unity Editor version 6.0 or later" and "Install the Unity CLI". | https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package |
| Editor version for Pipeline driving | "The CLI manages any Editor version. To drive a running Editor through the Unity Pipeline package, use Unity 6.0 LTS or later." | https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli |
| Unity CLI OS support | "Windows 10 21H1 or newer. Linux RHEL 9, Ubuntu 20.04, Debian 11 and later. Requires glibc 2.31 or newer. CentOS 8, RHEL 8, Amazon Linux 2 aren't supported. macOS 14 and newer." | https://docs.unity.com/en-us/unity-cli/use-unity-cli |
| CLI tools used by install steps | `curl` (Unity CLI install script), `git` (manual plugin install / Claude Code & Codex plugin CLI), `claude` CLI (Claude Code terminal install), `codex` CLI, `grok` CLI, `agy` CLI (Antigravity), `copilot` CLI, `npx` (optional individual skills from `Unity-Technologies/skills`: `npx skills add Unity-Technologies/skills`) | https://docs.unity.com/en-us/unity-cli/use-unity-cli ; https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md |
| Unity CLI availability | "The Unity Hub now automatically installs the Unity CLI." / README: "If you use the Unity Hub, you likely have the CLI already: the Hub now installs it automatically." | https://docs.unity.com/en-us/unity-cli ; https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md |
| License | `unity license status` exits `4` when no license is active, so it works as a scriptable health check. CLI workflow requires "you're signed in and licensed"; license activation commands are documented. Unity Editor use requires an active license (signing in to Unity Hub/Editor activates a named-user license; floating license assigned when Editor starts). | https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/auth-license-cloud.md ; https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/common-workflows.md ; https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/licenses-and-activation/license-overview |
| Licensing vs Unity AI | "The CLI is free and separate from Unity AI. Installing the CLI doesn't require a Unity AI subscription." | https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli |
| Network | "The CLI drives a local Editor offline. It runs on your machine, and the local pipeline server accepts connections on localhost only." | https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli |

### 1.4 Exact install commands per client (verbatim from README)

Source for all commands in this section: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md
(also mirrored for Codex/Grok/Antigravity in https://docs.unity.com/en-us/ai/unity-plugin/codex , `/grok`, `/antigravity`).

#### Claude Code

Inside a Claude Code session (these are slash commands):

```text
/plugin marketplace add Unity-Technologies/unity-agent-plugin
```

```text
/plugin install unity@unity-agent-plugin
```

From a terminal:

```bash
claude plugin marketplace add Unity-Technologies/unity-agent-plugin
claude plugin install unity@unity-agent-plugin
```

Scope option (docs): `claude plugin install unity@unity-agent-plugin --scope local` (scopes: User / Project / Local; terminal default is user scope).
Source: https://docs.unity.com/en-us/ai/unity-plugin/claude-code

#### Codex

```bash
codex plugin marketplace add Unity-Technologies/unity-agent-plugin
```

```bash
codex plugin add unity@unity-agent-plugin
```

#### Grok

In Grok Build: open `/marketplace`, search for Unity, press `i`.

Terminal:

```bash
grok plugin install Unity-Technologies/unity-agent-plugin --trust
```

#### Antigravity

In the Antigravity app: **Customizations** > **Plugins**, search for Unity, install.

Terminal:

```bash
agy plugin install https://github.com/Unity-Technologies/unity-agent-plugin
```

#### GitHub Copilot CLI

```bash
copilot plugin marketplace add Unity-Technologies/unity-agent-plugin
```

```bash
copilot plugin install unity@unity-agent-plugin
```

README note: "The plugin commands work without a Copilot plan, but using the skills needs one."

### 1.5 Verify plugin installation per client

Source: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md

- **Claude Code**: type `/unity:` → `/unity:using-unity` appears in the command list. `/plugin` shows `unity` as installed and enabled.
- **Codex**: run `codex plugin list`, expected output:

```text
PLUGIN                    STATUS              VERSION
unity@unity-agent-plugin  installed, enabled  0.1.10-beta
```

  Also: start a new Codex session and enter `/unity:` to see skills in the slash menu (docs).
  Source: https://docs.unity.com/en-us/ai/unity-plugin/codex
- **Grok**: type `/` → `using-unity` appears in the slash menu (plain name; plugin-qualified form `/unity:using-unity` when another skill shares the name). Run `grok plugin list` to see `unity`, and `grok plugin details unity` to list what it provides.
- **Antigravity**: run `agy plugin list`, expected output:

```text
- unity (enabled, 0.1.10-beta)
```

- **GitHub Copilot CLI**: run `copilot plugin list`, expected output:

```text
Installed plugins:
  • unity@unity-agent-plugin (v0.1.10-beta)
```

  `copilot skill list` lists `using-unity` under "Plugin skills". `copilot instruction list` shows the plugin instruction (`com.github.copilot/rules/unity.mdc`).

### 1.6 Manual install (clone + link skills)

Source: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md

```bash
git clone https://github.com/Unity-Technologies/unity-agent-plugin.git
```

```bash
cd unity-agent-plugin
```

**Claude Code**

```bash
mkdir -p ~/.claude/skills
for d in "$PWD"/skills/*; do ln -sfn "$d" ~/.claude/skills/"$(basename "$d")"; done
```

**Codex**

```bash
mkdir -p ~/.agents/skills
for d in "$PWD"/skills/*; do ln -sfn "$d" ~/.agents/skills/"$(basename "$d")"; done
```

**GitHub Copilot in Visual Studio and VS Code**

```bash
mkdir -p ~/.copilot/skills
for d in "$PWD"/skills/*; do ln -sfn "$d" ~/.copilot/skills/"$(basename "$d")"; done
```

README notes: Visual Studio 2026 (version 18.5 or later) doesn't install plugins but its Copilot agent mode reads skills from `~/.copilot/skills`. Copilot also reads `~/.claude/skills` and `~/.agents/skills`. On Windows, copy the `skills/using-unity` folder into `%USERPROFILE%\.copilot\skills` instead. Skills load from the next session onward; update with `git pull`; manually installed skills don't appear under a `unity:` prefix.

### 1.7 Update / remove commands

Source: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/.github/README.md and client docs pages.

- Claude Code: `/plugin marketplace update unity-agent-plugin` (force refresh). Troubleshooting stale skills: `rm -rf ~/.claude/plugins/cache` then restart and reinstall. (https://docs.unity.com/en-us/ai/unity-plugin/claude-code)
- Codex: `codex plugin marketplace upgrade unity-agent-plugin` ; remove: `codex plugin remove unity@unity-agent-plugin` (https://docs.unity.com/en-us/ai/unity-plugin/codex)
- Grok: `grok plugin update unity` ; remove: `grok plugin remove unity` (https://docs.unity.com/en-us/ai/unity-plugin/grok)
- Antigravity: `agy plugin uninstall unity` ; disable/enable: `agy plugin disable unity` / `agy plugin enable unity` (https://docs.unity.com/en-us/ai/unity-plugin/antigravity)
- GitHub Copilot CLI: README lists install/verify only; no update/remove commands are documented there.

### 1.8 Unity CLI's built-in setup commands (alternative to per-client plugin CLI)

From the `unity-cli` skill reference shipped in the official plugin/skills repo: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md

- `unity setup claude` — installs the Unity plugin (`claude plugin marketplace add anthropics/claude-plugins-official`, `claude plugin install unity@claude-plugins-official`, user scope) then the Unity skills into `~/.claude/skills`.
- `unity setup codex` — runs `codex plugin marketplace add Unity-Technologies/unity-agent-plugin`, then `codex plugin add unity@unity-agent-plugin`; also installs Unity skills for the `codex` client.
- `unity setup grok` — runs `grok plugin install Unity-Technologies/unity-agent-plugin --trust`; also installs Unity skills for `grok`.
- `unity setup antigravity`, `unity setup copilot`, `unity setup qwen`, `unity setup vscode`, `unity setup opencode`, `unity setup all`.
- All support `--dry-run` and machine formats.

`unity skill install` variants:

```bash
unity skill install --list
unity skill install claude-code
unity skill install --all
unity skill install cursor --local
unity skill install cursor --skill new-unity-project
unity skill install cursor --skill create-ui --skill localize-unity-project
unity skill install cursor --skill create-ui,localize-unity-project
unity skill install claude-code --yes
unity skill install codex --dry-run
```

Source: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md

Note from the Unity CLI security page: "The CLI install scripts automatically configure your AI agents, which can add plugins and skills. To skip this step and install only the plugins and skills that you trust, set `UNITY_CLI_SKIP_SETUP=1`."
Source: https://docs.unity.com/en-us/unity-cli/unity-cli-security

### 1.9 What the plugin adds to an agent session

- One skill, `using-unity` (index of 35 skills); individual skills are not exposed as slash commands in the plugin.
- A session-start instruction:
  - Claude Code: `SessionStart` hook in `hooks/hooks.json` printing: "If you're working on a Unity project, or the user is starting a new game project, always load the using-unity skill first: it has references for every part of game development with Unity and its ecosystem. Check its references against each request, even when the request doesn't explicitly mention Unity."
  - GitHub Copilot CLI: plugin rule `com.github.copilot/rules/unity.mdc`.
  - Antigravity: plugin rule `rules/AGENTS.md`.
  - Codex/Grok: nothing added; they find `using-unity` from the skill list.
- README warning: "the skills have your agent change your project directly... Not every change is logged or can be undone from the Editor, so keep your project under version control and commit before asking for larger changes."
- The plugin **only ships skills and does not use an MCP server**; skills that control the Editor run Unity CLI commands. (https://docs.unity.com/en-us/ai/unity-plugin/claude-code)

### 1.10 pi compatibility status

- pi is **not** a supported client in the plugin README, Unity plugin docs, or Unity CLI setup/skill client lists.
- pi's own docs state: "Pi also supports the Agent Skills locations `~/.agents/skills/` and `.agents/skills/`." Source: `/Users/arif/.pi-bolt/npm/1.4.9/pi-bolt-darwin-arm64/docs/skills.md` (lines 59–61).
- Therefore skills placed in `~/.agents/skills` (the Codex manual-install directory and the Codex skill-install target) are discoverable by pi. This is an inference from pi's documented search path, not a Unity-supported pi integration.

## 2. Unity CLI vs legacy MCP server

Source for this entire section: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli ("Unity CLI as the replacement for the in-Editor MCP server", last updated about a month before retrieval).

### What is deprecated and what is not

- "Unity has deprecated the MCP server included in the in-editor AI assistant package." That package is `com.unity.ai.assistant`; the server runs in the Editor and MCP clients connect directly to it.
- "The `unity mcp` command in the Unity CLI replaces the in-Editor server. The Unity CLI includes its own MCP server, built on the Unity Pipeline package. It uses the same protocol, so your MCP client connects the same way it does today."
- "The MCP mode in the Unity CLI is not part of the deprecation. It remains fully supported. Some agents and harnesses can't run arbitrary shell commands, and some run models that don't compose command lines reliably. MCP mode supports these cases."
- "The `unity` command and `unity eval` commands drive the Editor directly, without MCP in between. They're faster and use fewer tokens than MCP. Use these commands if your agent can run shell commands."
- Third-party MCP packages from GitHub are unaffected.

Affected matrix (verbatim table):

| Your setup | Affected |
|---|---|
| The in-editor AI assistant package with its MCP server enabled to connect an MCP client | Yes |
| A third-party MCP package installed from GitHub | No |
| The `unity mcp` or `unity command` commands from the Unity CLI | No |

### Migration steps to the Unity CLI (verbatim)

1. Install the Unity CLI.
2. Run `unity pipeline install`.
3. Configure your MCP client to use the Unity CLI's MCP server:
   `unity mcp configure <client>` — "Replace `<client>` with the name of your client, for example, `claude`, `cursor`, `vscode`, or `windsurf`. This updates the client's configuration file to use the Unity CLI's MCP server instead of the in-Editor MCP server."
4. `unity mcp configure --list` — "to see all supported clients and their current configuration status."
5. Install the Unity skills: `unity skill install <agent-name>`.

### Capabilities (verbatim excerpts)

- **Editor versions**: "The CLI manages any Editor version. To drive a running Editor through the Unity Pipeline package, use Unity 6.0 LTS or later."
- **Network access**: "The CLI drives a local Editor offline. It runs on your machine, and the local pipeline server accepts connections on localhost only."
- **Licensing**: "The CLI is free and separate from Unity AI. Installing the CLI doesn't require a Unity AI subscription. The CLI works with the agent you already use, or with no agent."
- **AI agent usage**: The CLI also works with no AI agent at all: install/manage Editor versions, manage projects, run headless builds, run test suites. "These capabilities make the CLI usable as a continuous integration (CI) tool on its own."
- Note: "Versions 2.13 and later of the in-editor AI assistant package fix a conflict between the CLI and the in-editor AI assistant package. If your project uses an earlier version, update the package."

### Relationship to the official agent plugin (important correction to plan wording)

Plan §5.1 says the official plugin combines Unity CLI, skills, and MCP. From the plugin README and Unity docs:

- The plugin itself ships **skills only** ("The plugin only ships skills and doesn't use a Model Context Protocol (MCP) server"). Source: https://docs.unity.com/en-us/ai/unity-plugin/claude-code
- Skills invoke the **Unity CLI**, which must be installed separately (or Hub-installed). MCP is optional and lives in the **Unity CLI** (`unity mcp` / `unity mcp configure <client>`).
- To set up the separate MCP server, the docs say: "Run `unity mcp configure`." Source: https://docs.unity.com/en-us/ai/unity-plugin/claude-code
- The legacy in-Editor MCP server (`com.unity.ai.assistant`) is deprecated. Source: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli

## 3. Unity CLI installation and prerequisites

### Install commands (verbatim)

Source: https://docs.unity.com/en-us/unity-cli/use-unity-cli (also in `unity-cli.md`: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/using-unity/references/unity-cli/unity-cli.md)

Check first:

```bash
which unity && unity --version
```

macOS / Linux:

```bash
curl -fsSL https://unity.com/install.sh | bash
```

Windows (PowerShell):

```powershell
irm https://unity.com/install.ps1 | iex
```

After installing, "open a new shell so `unity` is on PATH and verify with `unity --version`."

Alternative package-manager installs (same page):

```bash
brew install --cask unity-cli
```

```bash
winget install Unity.CLI
```

Linux apt/dnf repository registration commands are listed on the page (not reproduced here because this project's hosts are macOS/Windows).

Update:

```bash
unity self-update
```

To install a specific version:

```bash
unity self-update --target <version>
```

### Common tasks (verbatim from docs page)

```bash
unity --help                                # Top-level help
unity install lts                           # Install the latest LTS Editor
unity install-modules --editor-version 6000.3.7f1 -m ios  # Add the iOS module
unity editors -i                            # List installed Editors
unity open ./MyProject                      # Open a project
unity shell                                 # Run many commands in one interactive shell
unity doctor                                # Print a diagnostic snapshot
```

Sign in:

```bash
unity auth login
unity auth status
```

Create local-only project (avoids Unity Cloud by default):

```bash
unity projects create MyGame --no-cloud
```

Open a project:

```bash
unity open ./MyProject
```

Source: https://docs.unity.com/en-us/unity-cli/use-unity-cli

### Pipeline package installation (needed to drive the Editor)

Source: https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package

Prerequisites: "Install the Unity Editor version 6.0 or later" and "Install the Unity CLI".

Steps (verbatim):

1. Close and reopen your terminal after you install the Unity CLI.
2. Open your project in the Unity Editor.
3. Open a Terminal window (macOS) or Powershell (Windows).
4. Run `unity auth login` to sign in.
5. Run `unity pipeline install` to install the Unity Pipeline package and its dependencies. "By default, the command targets the current directory or the running Editor instance."
   - "The command also installs the `unity-pipeline` agent skill for your AI agents. To install the skill for another agent, run `unity skill install <client> --skill unity-pipeline`."
6. Return to the Unity Editor and wait for the project to recompile with the new Unity Pipeline package.
7. In the terminal, run `unity pipeline editors` to verify the installation. "Verify that `Pipeline: Installed` appears."

Connect to a running Editor:

```bash
unity command
```

If more than one Editor instance is open:

```bash
unity command --project-path=<path-to-your-project>
```

### Security model facts relevant to enabling agents

Source: https://docs.unity.com/en-us/unity-cli/unity-cli-security

- Pipeline package exposes two endpoints on loopback `127.0.0.1`: HTTP API and Pipeline protocol connection. Server listens on localhost only in Pipeline package 0.8.0 and later.
- Auth token generated at server start and stored in `Library/Pipeline/.unity-pipeline-port`.
- `unity command script eval` runs C# in the connected Editor; cannot be disabled. To hide eval from an MCP client only: `unity mcp --exclude-tools script eval`.
- Pipeline runtime server in Player builds is disabled by default (Project Settings > Pipeline > Runtime).
- Best practices include keeping the project in version control, committing before agent sessions, using a copy for exploratory agent sessions, and limiting tools with `--tools` / `--exclude-tools` on `unity mcp`.

## 4. Verifying agent-to-editor access (plan M0.02)

### What M0.02 asks for

Plan line 785: `M0.02 | Install official agent plugin, inspect editor and console | M0.01 | observed tool interaction and logs`
Plan §5.1: "Verifikasi agent dapat membaca project, scene hierarchy, console dan menjalankan tindakan editor yang didukung. Bila MCP tidak mendukung operasi tertentu, buat C# Editor tool yang idempotent atau gunakan Unity batchmode; jangan mengklaim operasi berhasil tanpa bukti."

### Tools/commands that read project, hierarchy, console, and run editor actions

All commands below are verbatim from the official `unity-cli` and `unity-pipeline` skills shipped in the plugin repo/skills repo:
- https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/using-unity/references/unity-cli/unity-cli.md
- https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/using-unity/references/unity-pipeline/SKILL.md (repo tree: `skills/using-unity/references/unity-pipeline/`)
- https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/common-workflows.md
- https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md
- https://docs.unity.com/en-us/unity-cli/reference/editor-project-commands

**0. Discover what exists**

```bash
which unity && unity --version
unity status
unity command
unity commands --grep <pattern>
unity command --query <term>
```

- `unity status`: "Shows the live state of connected Editors: port, project path, version, and process ID." Look for state `"ready"`.
- `unity commands --grep <pattern>` and `unity command --query <term>` search built-in commands, the plugin catalog, and the connected Editor's Pipeline commands.
- Always pass `--project-path <project>` or run from inside the project folder.

**1. Read the Unity project (disk)**
- Agent's ordinary file tools for `ProjectSettings/ProjectVersion.txt`, `Packages/manifest.json`, `Packages/packages-lock.json`, C# source, `.meta` files, etc. (Unity documents no special CLI command for plain project-file reads; `unity-cli.md` workflow step 5 uses `script eval` for live state.)
- CLI project listing / info: `unity projects list` / `unity editors -i` / `unity status --format json`.
- Source: https://docs.unity.com/en-us/unity-cli/reference/editor-project-commands , https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md

**2. Read scene hierarchy**

```bash
unity command scene get_hierarchy
unity command gameobject find
unity command component
unity command asset find
```

- `scene get_hierarchy`: "Print the active scene's hierarchy" (Pipeline command table in `integration-advanced.md` line ~785).
- `gameobject find`: "Query the active scene for GameObjects".
- Source: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md and https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-pipeline/SKILL.md

**3. Read console logs**

```bash
unity command console status
unity command console get --level error
unity command console get -- --since <saved cursor> --level error
```

- Workflow step 3: run `unity command console status` first and keep its cursor.
- Final checks: `unity command console status` → "groundTruth.consoleErrors must be 0, compilationFailed false"; `unity command console get --level error` → "read any errors it reports".
- Guardrail: "Never run `console clear`: it also deletes the user's own entries. Read only your own entries, from a cursor you saved before your first Editor operation."
- Source: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/using-unity/references/unity-cli/unity-cli.md ; https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-pipeline/SKILL.md

**4. Run supported Editor actions / arbitrary C# / tests / screenshots**

```bash
unity command editor status
unity command editor.playmode start
unity command script recompile
unity command script recompile_status
unity command script eval --caller plugin --skill unity-cli 'new UnityEngine.GameObject("Joe");'
unity command script run --file AgentScripts/Build.cs --entry Build.All
unity command test list --mode editor
unity command test run --mode editor --filter MyFixture.MyTest
unity command capture game_view --output-path Screenshots/hud.png
unity command scene save
```

- `--caller plugin --skill <name>` is the labeling flag the skill requires on every `unity command` invocation (skill's instructions say `--skill` is the skill whose instructions produced the call; e.g. `--skill unity-cli` from that skill, or `--skill unity-pipeline` from a task skill).
- `script eval` examples and `scene`/`gameobject`/`component`/`prefab`/`asset` authoring commands are in `unity-pipeline/SKILL.md` §5–§8.
- Source: https://github.com/Unity-Technologies/unity-agent-plugin/blob/main/skills/using-unity/references/unity-cli/unity-cli.md ; https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-pipeline/SKILL.md

**5. Waiting / readiness / compile checks**

```bash
unity status --until-ready --project-path <project>
unity pipeline editors
unity wait ready --project-path ./MyProject
unity command script recompile --wait
unity command editor set_auto_tick --enabled true
```

- `unity status --until-ready` waits until the Editor is ready; exit 6 if it never reaches ready.
- "Installed the Pipeline package while the Editor was already open? ... `unity status` reports `STATUS_PIPELINE_LOAD_PENDING`... ask the user to switch to the Unity Editor window, then re-run `unity status --until-ready`."
- Safe Mode: compile errors boot Editor into Safe Mode where Pipeline package doesn't load; `unity status` reports Safe Mode and lists compile errors (`safeMode.compileErrors` under `--format json`).
- Source: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/common-workflows.md ; https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md ; https://docs.unity.com/en-us/unity-cli/reference/editor-project-commands

**6. MCP path (for clients that cannot run shell commands)**

```bash
unity mcp
unity mcp --project-path /path/to/MyProject
unity mcp --tools "script.eval,capture.*"
unity mcp --exclude-tools "exec,script.eval,script.eval_file,test.run"
unity mcp --tool-groups
unity mcp configure --list
unity mcp configure claude
unity mcp configure claude-code
unity mcp configure cursor --local
unity mcp configure claude --project-path /path/to/MyProject
unity mcp configure vscode --yes
unity mcp configure vscode --dry-run
```

- `unity mcp configure <client> --list` shows supported clients/current config status.
- `unity mcp configure` writes `--tool-groups` into entries it creates; it can migrate legacy in-Editor MCP entries (`--replace-legacy` removes the legacy relay entry without asking).
- `unity mcp` server starts even with no Editor running and reports not connected.
- Source: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/integration-advanced.md and https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli

### License and Editor requirement for item 3

- Editor required: yes. `unity status` needs a running Editor with the Pipeline package; Pipeline prerequisites: Editor 6.0+ and Unity CLI; Pipeline package listens on localhost via the open Editor. Sources: https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package , https://docs.unity.com/en-us/unity-cli/unity-cli-security
- Active license required: yes for Editor use. `unity license status` exits `4` when no license is active (scriptable health check). Unity licensing overview: named user licensing "requires you to sign in to the Unity Hub or the Unity Editor... Signing in activates your license on the current computer"; floating licensing assigns a license "whenever an organization member starts the Unity Editor". CLI activation commands: `unity license activate` / `--personal --accept-eula` / `--serial` / `--floating` / `--file` / `--generate-request`; `unity auth login` for account sign-in. Sources: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/auth-license-cloud.md , https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/licenses-and-activation/license-overview , https://docs.unity.com/en-us/unity-cli/reference/accounts-licenses-cloud-commands
- CLI itself does not require a Unity AI subscription; installing the CLI doesn't require one. Source: https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli
- CI specifics: `unity doctor --ci` has check code `LICENSE_NONE` and `EDITOR_NOT_INSTALLED`; CLI workflow docs run `unity license status --format json` and `unity license activate` before Editor work. Sources: https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/diagnostics-maintenance.md , https://raw.githubusercontent.com/Unity-Technologies/skills/main/skills/unity-cli/references/common-workflows.md

### What "observed tool interaction and logs" evidence should look like for M0.02

Documented, expected evidence (exact commands and observable outputs):

1. Plugin installed + session hook present:
   - Claude Code: `/plugin` shows `unity` installed/enabled; `/unity:` lists `/unity:using-unity`.
   - Codex: `codex plugin list` shows `unity@unity-agent-plugin  installed, enabled  0.1.10-beta`.
   - Copilot CLI: `copilot plugin list` shows `unity@unity-agent-plugin (v0.1.10-beta)`.
   - Antigravity: `agy plugin list` shows `- unity (enabled, 0.1.10-beta)`.
   - Grok: `grok plugin list` shows `unity`; `grok plugin details unity` lists components.
2. Editor reachable: `unity status --format json` shows an instance with `state` = `ready` for the project path (or `unity status --until-ready --project-path <project>` succeeds).
3. Project inspected live: `unity command scene get_hierarchy` returns active scene objects; `unity command gameobject find` returns objects; `unity command script eval --caller plugin --skill unity-cli 'return EditorSceneManager.GetActiveScene().name;'` returns the active scene name (example command form from `unity-pipeline/SKILL.md` §5).
4. Console inspected: `unity command console status` returns `groundTruth.consoleErrors: 0` and `compilationFailed: false`; `unity command console get --level error` is empty or lists known errors; capture raw JSON/log output as evidence.
5. Supported Editor action: e.g. `unity command scene save` / `unity command gameobject create --name Enemy --primitive cube` (then remove/revert per Git) / `unity command script recompile --wait` / `unity command test run --mode editor --filter <fixture>`; record exact commands and output.
6. `unity pipeline editors` shows `Pipeline: Installed` for the project Editor (verification step from Pipeline package docs).
7. Save logs: `unity --format json --version`, `unity env --format json`, `unity doctor --format json`, `unity status --format json` outputs; CLI logs under `logDirectory` from `unity doctor` (`/Users/arif/Library/Application Support/UnityHub/logs` on this machine).

---

# Pending local verification

## Observed machine state on 2026-12-16 (read-only checks; no installs performed)

Environment:

- macOS 27.0.1, build 26A434, arm64 (`sw_vers`, `uname -m`). Meets documented Unity CLI OS requirement macOS 14+.
- `/Applications/Unity Hub.app` **exists** (binary at `/Applications/Unity Hub.app/Contents/MacOS/Unity Hub`, 50,928,688 bytes). This contradicts the task brief's assumption that Unity Hub is not installed.
- Unity CLI **is installed**: `/Users/arif/.unity/bin/unity`, version `1.3.0`; Hub record `~/Library/Application Support/UnityHub/cli-install.json` shows `"version": "1.3.0"`, `"installedAt": "2026-12-16T03:09:16.000Z"`.
  - `which unity` in a fresh non-login shell returns nothing; `~/.unity/env` adds `/Users/arif/.unity/bin` to PATH.
  - `unity doctor` warns: `checks.0.id binary-on-path`, `status warn`, `params.dir /Users/arif/.unity/bin` — CLI not on current PATH until shell restart/source env.
- **No Unity Editor installed**: `unity editors -i` prints only the header (`version alias architecture location default upgradeTo modules`); `~/Library/Application Support/UnityHub/editors.json` does not exist; `/Applications/Unity/Hub/Editor` does not exist.
- **No active license**: `unity license status` prints `License: none active. Run unity license activate to activate one.`; `/Library/Application Support/Unity` does not exist; `~/Library/Unity` does not exist.
- **Not signed in**: `unity doctor` reports `auth.loggedIn false`, `auth.sessionState none`, `editors` empty.
- **No connected Editor**: `unity status` prints only the header (`port state project version pid`).
- `/Volumes/External/Dev/tabrak` is **not a git repo** (`git status` fails; only `plan.md`, `.DS_Store`); no Unity project exists yet (M0.01 not done).
- Agent CLIs found: `codex` at `/Users/arif/.local/bin/codex`, `agy` at `/Users/arif/.local/bin/agy`, `pi`/`pi-bolt` at `/Users/arif/.local/bin/pi*`. Not found: `claude`, `grok`, `copilot`.
- Unity CLI skills already installed by the CLI installer (per `unity skill install --list`, CLI 1.3.0, 36 pinned skills at commit `47a7723ca7f8`):
  - `codex` (OpenAI Codex CLI) → `/Users/arif/.agents/skills/unity-cli` (plus `new-unity-project` and 35 Unity skills, "35 installed · 0 outdated")
  - `vscode` (VS Code / GitHub Copilot) → `/Users/arif/.copilot/skills/unity-cli` (installed)
  - `cursor` (Cursor) → `/Users/arif/.cursor/skills/unity-cli` (installed)
  - `claude-code` → `/Users/arif/.claude/skills/unity-cli` not installed
  - `claude-desktop`, `grok`, `windsurf`, `cline` not installed
  - No `using-unity` skill found in `/Users/arif/.agents/skills` — i.e. the **official plugin** (`unity@unity-agent-plugin` / `using-unity`) was not observed installed.
- `~/.codex/plugins/cache` contains no `unity` plugin; no Unity entry in `~/.codex/config.toml` (grep returned nothing). `codex plugin list` did not return within 3 minutes in this shell (twice) — status of Codex plugin registry remains **unverified locally**.
- Side effect note: running `unity license status` caused the CLI to acquire the Unity licensing client module to `~/Library/Application Support/UnityHub/external-modules/licensingClient` (seen in `unity doctor` recentLog, 2026-12-16T03:10:04Z). No Unity Editor, plugin, or package was installed by this research.

## What CAN be verified on this machine right now

- Host OS compatibility with Unity CLI: macOS 27.0.1 ≥ macOS 14 (documented minimum).
- Unity CLI binary present and runnable: `~/.unity/bin/unity --version` → `1.3.0`.
- CLI diagnostics: `unity doctor` (PATH warning, no auth, no editors).
- No Editor installed, no license active, no connected Editor, not signed in — all observed with exact commands above.
- Unity CLI skills installed for `codex`, `vscode`, `cursor` skill clients (`unity skill install --list`).
- `pi` reads `~/.agents/skills` per pi docs, so it can see the CLI-installed `unity-cli`, `unity-pipeline`, `new-unity-project` skills — but this is not an officially supported Unity client setup.
- Official plugin repo contents/README/releases/manifests/skills fetched and documented above.

## What CANNOT be verified on this machine right now (pending)

1. **Official plugin install via any client** — not installed; requires network + client CLI (`codex`, `agy`, etc.) and changes to machine config, which this task forbids. Pending:
   - Codex: `codex plugin marketplace add Unity-Technologies/unity-agent-plugin` then `codex plugin add unity@unity-agent-plugin`; verify `codex plugin list` output.
   - Antigravity: `agy plugin install https://github.com/Unity-Technologies/unity-agent-plugin`; verify `agy plugin list`.
   - Claude Code/Grok/Copilot CLI: those CLIs are not installed here.
2. **`codex plugin list` verification** — command did not return in this environment; pending in an interactive terminal.
3. **Editor install, version pin, and license activation** — no Editor (incl. Unity 6.7 LTS required by plan), no license, no sign-in. Pending: install Editor + iOS/Android modules via Hub or `unity install`, then `unity auth login` / `unity license activate` and verify `unity license status` exits 0.
4. **Pipeline package install and Editor connection** — impossible without an open Editor. Pending:
   - create/open Unity project first (M0.01),
   - `unity pipeline install --project-path <project>`,
   - verify `Pipeline: Installed` via `unity pipeline editors`,
   - `unity status --until-ready --project-path <project> --format json` → state `ready`.
5. **Agent-to-editor reads/actions** — cannot run `unity command scene get_hierarchy`, `unity command gameobject find`, `unity command console status`, `unity command console get --level error`, `unity command script eval ...`, `unity command editor.playmode start`, `unity command test run ...` with no Editor running.
6. **M0.02 acceptance evidence** — observed tool interaction and logs cannot be produced until steps 1, 3, 4 above are complete.
7. **Unity 6.7 LTS compatibility** — official docs state Unity 6.0+/6.0 LTS or later; no explicit 6.7 statement in the plugin/CLI docs retrieved. Must be verified once a 6.7 Editor is installed (e.g. `unity pipeline editors` → `Pipeline: Installed`, `unity status` ready, `unity command console status`).
8. **`unity command` command catalog for the project** — must be queried from the live Editor (`unity command`, `unity command --query <term>`) because command availability depends on Editor/Pipeline version; do not assume names beyond documented examples.

## Suggested local verification sequence once Editor + license exist (all commands verbatim from official docs)

```bash
# 1. CLI and shell PATH
which unity && unity --version
# if not found: open a new shell or source ~/.unity/env (or add ~/.unity/bin to PATH)

# 2. Account + license + Editor
unity auth status
unity license status
unity editors -i
# if missing: unity auth login ; unity license activate ; unity install lts -m ios android

# 3. Plugin (Codex example; Antigravity alternative shown in section 1.4)
codex plugin marketplace add Unity-Technologies/unity-agent-plugin
codex plugin add unity@unity-agent-plugin
codex plugin list

# 4. Pipeline package in the open project
unity auth login
unity pipeline install --project-path <project>
# wait for Editor recompile, then:
unity pipeline editors        # expect "Pipeline: Installed"
unity status --until-ready --project-path <project> --format json

# 5. Evidence of agent -> Editor access
unity command editor status
unity command scene get_hierarchy
unity command gameobject find
unity command console status
unity command console get --level error
unity command script eval --caller plugin --skill unity-cli 'return EditorSceneManager.GetActiveScene().name;'
```

Source for every command in this block: sections 1, 3 and 4 above; primary URLs repeated there.
