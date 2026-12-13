# Galina Server Manager

Windows WPF application for administering **Discreet Galina**, a modded *7 Days to Die* dedicated server.

## SSH reliability preview

- Light desktop UI with tabs: dashboard, players, items, POI, logs and settings.
- Read-only SSH connection through Windows OpenSSH (public-key authentication).
- Server status, memory, load and disk usage.
- Game and system logs, optional performance monitor log.
- Searchable item command catalogue; double-click copies a command.
- TLL Undercity landmark coordinates; double-click copies teleport.
- Windows GitHub Actions build and portable self-contained win-x64 publishing.

The SSH monitor is exercised in CI against OpenSSH and systemd on a Linux runner. Live VDS checks are pending. Server operations are read-only. Item IDs and coordinates are based on earlier administrative notes and must be checked against the installed game version/world. Original game item artwork is not bundled for licensing reasons.

## Build

Requirements: Windows 10/11, .NET 10 SDK.

```powershell
dotnet restore GalinaServerManager.slnx
dotnet run --project src/GalinaServerManager/GalinaServerManager.csproj
```

For a portable release, use [GitHub Releases](https://github.com/assassins377/GalinaServerManager/releases), or download the **GalinaServerManager-win-x64** artifact from the latest successful GitHub Actions run (or use `dotnet publish`).

## SSH setup

1. Ensure Windows OpenSSH is available: `ssh -V`.
2. Connect once manually to your server through PowerShell and validate its fingerprint.
3. Set SSH host, user and optionally an ed25519 key file in **Settings**.
4. Click **Save profile**, then **Check SSH** in Settings. Use **Check permissions** to inspect log access.
5. The program uses `StrictHostKeyChecking=yes` and `BatchMode=yes`; it will **not** disable host-key validation or ask for/store passwords.
6. Use a separate low-privilege monitoring user. Host and username are blank on first launch; root access is not required. The account needs a working shell (for example `/bin/bash`); `/usr/sbin/nologin` prevents remote commands.
7. The profile is saved locally in `%LOCALAPPDATA%\GalinaServerManager\profile.json` (host, username and key path only). No passwords or private key contents are stored.
8. Requests have a 25-second timeout. Remote command output, stderr and exit code are displayed separately; nonzero remote exit codes do not automatically mean SSH failed. Manual requests disable the SSH action buttons during the request. The dashboard runs separately.

## Journal access

Check permissions also runs `journalctl -u 7dtd.service -n 1 --no-pager`. Review its output and warnings: an empty journal does not prove access is granted. On Ubuntu, membership in `adm` or `systemd-journal` can grant broad journal access; prefer narrowly scoped access where possible. Reconnect after group changes. The application does not modify account permissions.

## Design

```text
src/GalinaServerManager/
  App.xaml, App.xaml.cs
  MainWindow.xaml, MainWindow.xaml.cs
  Models.cs
  SshClient.cs
.github/workflows/build.yml
```

Future milestones: gameplay console over restricted SSH, secure player moderation, real item icons loaded from local owned game files, POI importer and map, performance trends, protected backup workflows. Do not import mods into the live existing save until compatibility is verified.

## Safety

No secrets committed. Do not add a root password or a private SSH key to this repository. Grant minimal SSH privileges; commands currently run read-only. Source code is MIT-licensed; game textures and other proprietary game assets are not included.

## Dashboard

Enable auto-refresh on the home tab to sample CPU (one-second /proc/stat delta), RAM (MemAvailable), swap, root filesystem and service state every five seconds. Automatic samples reuse one SSH connection while enabled. Changing the SSH profile or closing the window cancels the current session. History holds 60 samples in memory; no samples are fabricated for missed intervals. Auto-refresh starts disabled and stops on connection or sampling errors. ActiveEnterTimestamp is the service activation time, not game readiness. Online player counts and service control are not included yet.

## Undercity

The Undercity tab reads ModInfo.xml, DLL file metadata, undercity_config.txt and the last 150 matching log lines from the existing /opt/7dtd installation. An empty filtered log displays an Undercity-specific message. SSH user needs read permissions. Console shortcuts copy commands only; no telnet access or configuration changes are performed.

## Releases

The Build and release workflow builds and checks the app on pull requests and main. To publish a preview, update the project version and run the same workflow on main with `publish_preview` enabled. The workflow uses the project version as the tag and skips versions already in GitHub Releases.
