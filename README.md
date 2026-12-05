<p align="center"><img src="assets/logo-256.png" width="120" alt="NETCOLLECT logo"></p>

<h1 align="center">NETCOLLECT</h1>

<p align="center">Read-only network collector and topology viewer for Cisco, Aruba ProVision, Aruba AOS-CX and FortiSwitch.<br>
Spanning tree, LLDP, interfaces, time/NTP and reachability. Everything stays on your PC.</p>

---

## What it does

- **Collects** from switches over SSH with the Windows built-in OpenSSH client. It runs **read-only** `show`/`get` commands only. A guard inside the program blocks anything else before it reaches the session.
- **Draws the topology** from LLDP. Switches, firewalls, routers and access points get icons, and you can move devices and cables. Sites appear as tabs, and you can add a floor plan or map behind the drawing.
- **Spanning tree**: root bridge, port roles, topology-change counters and a trail to the source, edge ports, BPDU guard/filter per port, and the BPDU-guard re-enable timer.
- **Interfaces**: errors, CRC, drops, Rx/Tx traffic, untagged/tagged VLANs, 802.1X and fibre optic levels (DOM). Problems are flagged red or amber.
- **Time & NTP**: device clock vs. this PC (red flag above 2 minutes), NTP servers, sync state and time zone.
- **Ping**: every device is pinged every minute while the window is open.
- **Insights per device**, exportable as a Markdown report. Each finding comes with a suggested configuration that you review and apply yourself.
- **Collect all + schedule** (daily or every N hours) and optional start with Windows.
- **Per-device logins**, encrypted with Windows DPAPI. Double-click a device to open an SSH session (Windows Terminal or SecureCRT).
- Supports **legacy SSH algorithms** (diffie-hellman-group1/14-sha1, hmac-sha1/md5) for older switches.

## Install

Download **`NETCOLLECT-Setup-<version>.exe`** from [Releases](../../releases) and run it. No administrator rights are needed.

| | Location |
|---|---|
| Program | `%LOCALAPPDATA%\Programs\NETCOLLECT` |
| Data (projects, collected output, scans, backups, logs) | `%USERPROFILE%\NETCOLLECT` |
| Saved logins (DPAPI), SSH known_hosts, window profile | `%LOCALAPPDATA%\NETCOLLECT` |

Requirements: Windows 10 1809 or newer, the **OpenSSH Client** optional feature (Settings → System → Optional features) and Microsoft Edge (for the app window).

Upgrading from *STP Topology* 1.x/2.x moves your data, saved logins and the start-with-Windows setting to NETCOLLECT, then removes the old program.

To uninstall, use Settings → Apps → NETCOLLECT. You are asked whether to keep the data folder.

> The installer is not code-signed. On the first run, Windows SmartScreen may show "Windows protected your PC". Choose *More info → Run anyway*, or sign the build with your organisation's certificate.

**Without installing:** `NETCOLLECT.html` (also in Releases) is the same interface as a single local web page. You import collected text files (SecureCRT collector scripts included) instead of collecting from the page.

## Privacy and security (GDPR)

- All data stays on the PC: configurations, project, logs and scans. There is no telemetry, no cloud service and no internet access.
- The program talks only to the devices you collect from (SSH), to SNMP/DNS/ICMP during scan and ping, and to its own window on `127.0.0.1`. The window is token-protected and accepts loopback connections only.
- Passwords for a job are held in memory only. Saved logins are encrypted with DPAPI (current Windows user) and never sent to the page. Passwords are masked in the collected output.
- The app window uses its own Edge profile, with no sign-in, sync, online spell-check or translation.
- Collected configurations contain sensitive data (password hashes, SNMP communities). Treat exported projects and reports the same way.
- This repository contains **no customer data**. The files in `web/samples` are synthetic.

## Read-only guarantee

Only these command forms can ever be sent: `show …` (no pipes or redirects), `get system status | get switch … | get router info routing-table all`, `diagnose stp instance list`, paging-off for the session, and `enable`. Words such as `configure`, `write`, `copy`, `delete`, `reload`, `set`, `clear` and `execute` are blocked anywhere in a line. See `ReadOnlyGuard` in [`src/NETCOLLECT.cs`](src/NETCOLLECT.cs).

## Build

Every push to `main` is built by GitHub Actions (Windows runner). The installer is attached as a workflow artifact. A tag `vX.Y.Z` creates a release with the installer, the standalone page and SHA-256 checksums.

To build locally on Windows:

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1          # needs Python 3 and Inno Setup 6
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -NoSetup # program + page only
```

| Folder | Content |
|---|---|
| `src/` | Windows program (C# 5, .NET Framework 4.x, no external dependencies): tray app, local web server, SSH collector (ConPTY + OpenSSH), scheduler, DPAPI logins |
| `web/` | the interface: `parser.js` (vendor output parsers), `app*.js`, `index.src.html`, `build.py` builds one self-contained HTML file; `test.js` parser tests |
| `installer/` | Inno Setup script |
| `assets/` | logo and icon |

To release, update `VERSION` and `App.Version` in `src/NETCOLLECT.cs`, then tag `vX.Y.Z`.
