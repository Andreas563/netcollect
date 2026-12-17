<p align="center"><img src="assets/logo-256.png" width="120" alt="NETCOLLECT logo"></p>

<h1 align="center">NETCOLLECT</h1>

<p align="center">Read-only network collector and topology viewer for Cisco, Aruba ProVision, Aruba AOS-CX and FortiSwitch.<br>
Spanning tree, LLDP, interfaces, time/NTP and reachability. Everything stays on your PC.</p>

---

> **NETCOLLECT 3.x is retired.** Use **[NETCOLLECT Desktop](https://github.com/Andreas563/netcollect-desktop)** (4.x) instead; it has every feature of 3.21.1 and more. On its first start it copies the 3.x project, vault key and saved logins from `%USERPROFILE%\NETCOLLECT` and `%LOCALAPPDATA%\NETCOLLECT`.
> The 3.x builds (releases) have been removed and nothing is built here any more. The source stays for reference; every version can still be checked out from its `v3.*` tag.


## What it does

- **Collects** from switches over SSH with the Windows built-in OpenSSH client. It runs **read-only** `show`/`get` commands only. A guard inside the program blocks anything else before it reaches the session.
- **Draws the topology** from LLDP. Switches, firewalls, routers and access points get icons, and you can move devices and cables. Sites appear as tabs, and you can add a floor plan or map behind the drawing.
- **Spanning-Tree page**: the active STP tree as a schematic sheet – only the cores in the left column (a switch whose uplink goes to a core that has no STP data, e.g. a FortiSwitch, hangs off the core it is cabled to; root ports on a trunk/LAG such as Trk10 or lag20 are matched to the cabled member port), every switch under the link it uses to reach the root, columns by hops from the core. Facts at the top (root and priority, switches, blocking ports, MST regions, links below 10G), colour by MST settings, effective MST region or topology changes, a Ring button per loop that STP blocks (dims everything else and explains where it is blocked), fit width / 100 %, find, and an inspector with the switch's findings, MST config, region root, root port, cost, priority, TCs and links. The detailed table of all switches is below it.
- **Scan & collect**: up to 254 addresses are probed at the same time, each on its own: ping (fills ARP), then SSH with a 3 s timeout and one slower second try (6 s if the address answers ping, 4 s if not; no retry when the port is refused). The progress bar moves with every address, and each switch that answers is identified and logged in to straight away, while the scan goes on. Only *Parallel sessions* switches run their commands at the same time; the others wait logged in.
- **VRRP / HSRP / active-gateway** are read thoroughly: ProVision “vrrp vrid N / virtual-ip-address”, CX and IOS-XE “vrrp N address-family ipv4 / address … primary”, Cisco “vrrp N ip” and “standby [N] ip” (also without a group), VSX “active-gateway ip”, FortiSwitch “config vrrp / set vrip”; the exit of a vrrp sub-block no longer ends the interface. What show vrrp / show standby reports counts too, and a VRRP owner's IP is not a duplicate.
- **Collect page**: the scan result card is gone – every switch a scan identifies goes straight into “3 · Collect from switches in this site” (other SSH hosts are listed in the job log). Each row has its own **Collect** button, and **+** next to the heading adds a switch by hand: IP or host name, optional name and vendor, and optionally its own login (saved encrypted), with “Add & collect”.
- **Sorting**: click a column header in any table to sort by it (▲ / ▼, click again to reverse); IP addresses and numbers sort as numbers, and the order is kept when the page is redrawn.
- **Switches found via LLDP that the scan did not find**: after a collection a window lists every neighbour switch that is not in the inventory and not in the scan result – “Collect selected”, “Add to drawing”, “Ignore all” or “Decide later” (until the next collection). The LLDP page has “Review unknown switches…”.
- **Live scan results**: during a scan and during Scan & collect the result list grows while hosts are found, with a scan progress bar next to the collection's.
- **Duplicates**: after every collection, devices that are the same switch are merged – same serial, base MAC or STP bridge MAC, an LLDP-discovered entry whose MAC (or exact name) belongs to a collected switch. A switch whose LLDP chassis MAC differs from its base MAC is recognised through the cable seen from both ends, and that MAC is remembered for it. Insights lists names used by more than one device, and two selected devices can be merged by hand (right-click › Merge).
- **Layer 3 page**: routing switches only (a switch with just a management IP and a default route is left out). Facts (L3 switches, IP interfaces, subnets, VRFs, gateway redundancy, DHCP relay, OSPF / BGP state, duplicate IPs), a table of every subnet with its gateway switch(es) and IPs, VRRP / HSRP / VSX active-gateway virtual IP, DHCP relay and warnings, OSPF neighbours and BGP peers with their state, and one closed block per switch with its IP interfaces (VLAN name, VRF, redundancy, relay, OSPF area, routed ports) and its routing table filterable by protocol. From the running-config plus the new read-only commands show ip ospf neighbor(s), show ip bgp summary / show bgp all summary, show standby brief, show vrrp (brief) and show ip route all-vrfs. Insights flags duplicate IPs, subnets with a gateway on several switches without VRRP/HSRP, OSPF neighbours not FULL and BGP peers not established.
- **Matching on names and interfaces, not IPs**: collected output is matched to a device by serial number, base MAC and then the hostname; an IP only matches a device that has no collected data yet (or the same name). Cables from LLDP never use names or IPs: the neighbour is found by its chassis MAC (base MAC / STP bridge MAC), then by the cable seen from the other end (its LLDP lists this switch's MAC – or, when no MACs are sent, the same pair of interfaces – with the local and remote interface swapped), then by the LLDP chassis id of an LLDP-discovered device.
- **Change a switch's IP**: edit it on the Collect page (IP column), on the Devices page or in the device panel – the next collection uses the new address. An IP you type is kept (✎): scans, LLDP and imports never replace it; clear the field to make it automatic again.
- **Spanning-tree mode per switch**: MSTP, RSTP, STP (802.1D / STP-compatible), PVST+, Rapid-PVST+ or off – read from “show spanning-tree” (protocol / force version) and the configuration (spanning-tree mode, force-version). The Spanning-Tree page has a mode fact box (marked when the site is mixed), “Colour by: STP mode”, a table of the modes with how each behaves and which switches run it, and the cables where two modes meet (the boundaries). The device panel and the inspector show the mode with what matters for it: region, revision, instances and boundary ports for MSTP; VLAN trees and the VLANs the switch is root for with PVST; convergence for classic STP. Insights flags mixed modes (with CLI to change the odd switches to the site's main mode), switches with spanning tree switched off, and classic 802.1D timers.
- **Topology changes – where they start** (Spanning-Tree page, under the drawing): for every switch the TC count, TCs per day, time of the last TC, the port they arrive on and whether they come from the root side, from a switch below, or start on a local port. The ports are followed hop by hop to the sources, which are ranked with advice and a suggested fix (edge + BPDU guard on host ports, root guard / TCN guard towards uncollected switches) and can be highlighted in the drawing. Switches whose last TC happened within 10 seconds of each other are grouped as one event with the probable starting point. A table shows root guard / TCN guard on the core's downlinks, with suggested CLI for the ones without root guard. The device inspector shows where that switch's TCs arrive and start.
- **LLDP page**: one closed block per switch, like the Interfaces page – open a switch to see its LLDP neighbours (Open all / Close all).
- **Collapsed by default**: switch blocks on the Interfaces and LLDP pages, Insights groups and the job log start closed; click to open.
- **Spanning tree**: root bridge, port roles, topology-change counters and a trail to the source, edge ports, BPDU guard/filter per port, and the BPDU-guard re-enable timer.
- **Interfaces**: errors, CRC, drops, Rx/Tx traffic, untagged/tagged VLANs, 802.1X and fibre optic levels (DOM). Problems are flagged red or amber.
- **Time & NTP**: device clock vs. this PC (red flag above 2 minutes), NTP servers, sync state and time zone.
- **Ping** tab: continuous ping of all or selected devices. You set the interval, the number of pings (10, 100, 1 000, 10 000 or unlimited), the timeout and the packet size. It shows live state, min/avg/max ms, TTL, sent/succeeded/failed, % failed, current and maximum consecutive failures, time since the last success and timestamps. Export as CSV or as a text report. Limits per run: 1 024 devices, 64 pings in flight and 400 pings/s, so memory use stays flat.
- **MAC vendors** come from the official IEEE registry, downloaded at build time. They cover network, firewall, Wi-Fi, IP phone, camera, printer, server, PC, IoT, AV and UPS vendors, and are shown for devices, LLDP neighbours and endpoints.
- **No duplicates**: every device has a UUID. Collected output is matched to an existing device by serial number, then by the IP it was collected from, base MAC, LLDP MAC, management IP and name. Existing duplicates are merged automatically. Devices you remove are not re-added from LLDP.
- **Clean deletes**: removing a device or a site also deletes its local files in the data folder: collected output, scan rows, the schedule, scheduled-run results, log lines and saved logins. Only files inside the data folder are touched, and never files that another device with the same IP still uses. Hourly project backups are kept (and rotated after 4 days) so a mistake can be undone.
- **Multi-select**: in the topology, left-drag a box on empty space, Shift/Ctrl-click to add or remove one device, and Ctrl+A for all. The Devices table has checkboxes. You can bulk edit (type, vendor, role, site, notes), collect, set logins, arrange and remove.
- **Insights per device**, exportable as a Markdown report. Each finding comes with a suggested configuration that you review and apply yourself.
- **Collect all + schedule** (daily or every N hours) and optional start with Windows.
- **⚙ Settings** (top right): themes, SSH client, snap to grid, default colours, access point display, collecting options and ping defaults.
- **Themes**: Midnight, Daylight and Nord, plus fun themes (Alien invasion 👽, Jungle 🦜, Deep ocean 🐙, Unicorn disco 🦄, Space cats 🐱 and Retro terminal) with background decoration and the occasional visitor flying across the drawing (device icons stay the same).
- **Topology layouts**: Schematic, STP tree, Root on the left, Radial from root and Organic. Each layout remembers its own positions per site, and ↻ Re-arrange recalculates it so that no devices or text overlap.
- **Schematic** view: the STP tree drawn from the root on the left, with compact cards and elbow lines. Uplink ports are shown as "49 → port 10", and the card colour shows the MST region/revision. Every working cable to a device further right, such as a second uplink to the other core, is drawn as an elbow line like the tree. Blocked/alternate paths are red dashed lines with ✕ and the port, and stack pairs sit together. The ISL between a stack pair is not drawn in any view; the pair frame shows the pair. There's also an option to hide STP-blocked cables.
- **Drawing**: each device is an icon with its text underneath. A switch shows the classic arrows (four directions for Layer 3) in one colour for every vendor, a router is round, a firewall is bricks and an AP shows Wi-Fi.
- **Stacks**: a switch counts as a stack only when its interfaces belong to more than one member (1/1/1 + 2/1/1, 1/24 + 2/24, Gi1/0/1 + Gi2/0/1). Stacks are drawn as 1U units on top of each other, with a blue frame and the header "STACK · N members". VSX, distributed trunking, vPC and FortiSwitch MC-LAG pairs are also called STACK, drawn with a purple frame and an outlined, labelled pair box.
- **Tags and badges**: right-click a device to add your own tag (text and colour). Columns ▾ › Badges & labels turns type tags, your tags, ROOT, TC, interface/clock warnings, the ping dot and port numbers on or off.
- **No guessing of gateways**: devices are no longer added just because an address ends in .1 or is a default gateway. Normal cables are solid lines; only blocked (dashed) and down (dotted) cables are not.
- **Groups**: select several devices, right-click and choose Group. Grouped devices get a dashed outline with the name, move together when you drag one of them, and stay together when you re-arrange. Right-click › Ungroup removes the group.
- **Device panel**: every section is open when you click a device (closing one only lasts while that device is selected), and table columns fit their content. Long text (VLAN lists, neighbour descriptions) is shortened – click it to see all of it. The buttons are SSH, Collect now, Cable from here and Remove; logins are set on 🔑 Credentials and SecureCRT scripts on the Export tab. Drag the edge of a column header to make it wider or narrower (double-click the edge to fit the content again); widths are remembered per table, also in the Interfaces, Devices and other tables.
- **Telnet fallback (opt-in, per site)**: “Try telnet if SSH fails” on the Collect page. Only used when SSH cannot connect (port closed, 5-second timeout, no common algorithms – never after a wrong password). Telnet sends the username only when the device asks for it, otherwise just the password. Telnet is unencrypted, so it is off by default; it runs the same read-only commands through the same guard, the job log and status say “via telnet”, and Insights flags every switch collected with telnet with CLI to enable SSH. Scheduled runs follow the site's setting.
- **Sites are separate**: each new site has its own default login, which starts empty. On the Collect page, “Use” chooses this site's own login or the default login of another site (or the shared default that older sites keep using). Saving a typed password stores it as this site's own login, never in another site's. Collecting, SSH and scheduled runs use the site's default login when a device has no login of its own. Opening another site forgets the selection, the device panel, the Spanning-Tree selection and the typed passwords. If a collection is running for another site, the Collect page says so.
- **Unknown switches via LLDP**: “Decide later” is not asked again until the program is restarted.
- **Many access points**: hundreds of APs are placed as compact rows under their switch and move with it; re-arranging, overlap handling and drawing treat them as satellites, so the drawing stays responsive (about 900 APs: under a second instead of freezing).
- **Starting the program**: a copy that was closed but not completely gone, or that no longer answers, is replaced automatically; Quit always ends the process.
- **SSH uses the device's own login**: double-click / SSH picks the same login as collecting – the device's own login (🔑 Credentials) first, otherwise the default login. The message shows which user and which login was used. Logins are matched on the IP regardless of spaces or upper/lower case, and passwords with quotes or backslashes are passed correctly to SecureCRT and OpenSSH.
- **Undo / redo**: ↶ and ↷ at the top right, or Ctrl+Z and Ctrl+Y (Ctrl+Shift+Z also redoes). Moving devices and cable bends, re-arranging, layout changes, groups, tags, edits, new or deleted devices, cables and sites can all be undone, up to 100 steps. Zoom/pan and settings are not steps, and the history is cleared when the program closes. Undoing a delete brings the device back in the drawing with its collected data, but files that the delete already removed from the data folder stay deleted.
- **Cleaner drawings**: ↻ Re-arrange swaps devices on the same level to reduce crossing cables, and moves a device out of the way when a cable would run through it (stack pairs and groups move as one). A cable is only bent when no move solves it. In the Schematic view, core switches (role core, or "core" in the name) are always the first column on the left, cards line up on their left edge so each switch's cables join one shared line, and extra uplinks have their own lane next to the tree lines.
- **Mouse**: right-drag (or middle-drag) moves the map, left-drag on empty space selects devices, and a right click without moving opens the menu.
- **Layout is saved by hand**: moving devices or cable bends, switching layout and map changes stay on screen until you press 💾 Save layout (↶ Discard goes back). You're warned before closing with unsaved layout changes.
- **Site tab menu** (right click): open, rename / settings, clone site, delete site.
- **🛠 Suggested fix** on findings: CLI per vendor (NTP, BPDU guard/filter, edge ports, root priority, MST region, interface checks, topology-change tracing) that you can copy and run by hand. NETCOLLECT itself only collects and pings, and never changes a switch.
- **Pages keep their scroll position** (the page and the scroll boxes inside it, such as the switch list and the job log, also when you start Collect selected / Collect all) when they are redrawn, e.g. after editing a login on the Collect page. The Columns menu scrolls when it is taller than the window.
- **Interface errors**: fewer than 1 000 CRC/FCS, input or output errors since boot are not flagged.
- **Interface findings** are a table: port, description, and each problem with its advice.
- **Find a device** on the topology by name, IP, serial number, model or MAC (Ctrl+F). Devices that don't match are dimmed, and Enter jumps to the device, in any site.
- **MST instances**: every configured instance (MST1, MST2 …) shows up in the STP instance list with its VLANs. ProVision switches are asked for each instance separately, and AOS-CX for all instances.
- **Interfaces** are grouped per switch and drawn only when you open a switch, at most 200 rows at a time ("Show all" for more). A button opens all switches that have problems.
- **Access points** are drawn as small icons; tick AP columns (name, IP, model, switch port) to show text.
- **Scan results** pick up the vendor and name found when a switch is collected.
- **🔑 Credentials** (top right): every saved login with its username, whether a password and an enable password are saved, when it last changed, and which devices use it. You can edit, delete, or add a login for several devices at once.
- **Running-config vs startup-config**: every collect also reads the saved configuration (`show startup-config`, ProVision `show config`) and compares it with the running-config. A switch whose running changes are not saved is flagged everywhere: **NOT SAVED** tag on the drawing, Insights (with the save command to run by hand), the device panel (with the differences) and the Devices list. NETCOLLECT never saves anything itself.
- **Running-config per switch**: view it (search, secrets hidden unless you tick *Show secrets*) or download it from the right-click menu, the device panel or the Devices list. The device panel's *Configuration* section shows what was read from it: contact, time zone, NTP, DNS, syslog, RADIUS/TACACS servers, SNMP versions, SSH/telnet/web, VLANs.
- **VRRP / HSRP / active-gateway partners** are drawn as a dashed purple arc between the switches that share a gateway (toggle under badges) and listed on the Layer 3 page. Addresses that belong to gateway redundancy are not reported as duplicate IPs, and a switch collected through a virtual IP is flagged.
- **Faster collect**: all switches connect and log in at once (10 s connect timeout); a switch that has logged in waits in a queue, and only *Parallel sessions* switches run their commands at the same time.
- **Per-device logins**, encrypted in the local vault. Double-click a device to open an SSH session (Windows Terminal or SecureCRT).
- Supports **legacy SSH algorithms** (diffie-hellman-group1/14-sha1, hmac-sha1/md5) for older switches.

## Install

Download **`NETCOLLECT-Setup-<version>.exe`** from [Releases](../../releases) and run it. No administrator rights are needed.

| | Location |
|---|---|
| Program | `%LOCALAPPDATA%\Programs\NETCOLLECT` |
| Data (projects, collected output, scans, backups, logs) | `%USERPROFILE%\NETCOLLECT` |
| Saved logins and vault key, SSH known_hosts, window profile | `%LOCALAPPDATA%\NETCOLLECT` |

Requirements: Windows 10 1809 or newer, the **OpenSSH Client** optional feature (Settings → System → Optional features) and Microsoft Edge (for the app window).

Upgrading from *STP Topology* 1.x/2.x moves your data, saved logins and the start-with-Windows setting to NETCOLLECT, then removes the old program.

To uninstall, use Settings → Apps → NETCOLLECT. You are asked whether to keep the data folder.

**If `.exe` downloads are blocked**, download **`NETCOLLECT-Setup-<version>.zip`** instead. It contains the same installer: unzip it and run the .exe.

**Portable (no installation):** download **`NETCOLLECT-<version>-portable.zip`** instead. Right-click the zip, choose Properties and tick Unblock. Then unzip it outside OneDrive and start `NETCOLLECT.exe`. It uses the same data and login folders as the installed version. To remove it, quit it from the tray icon and delete the folder.

> The installer is not code-signed. On the first run, Windows SmartScreen may show "Windows protected your PC". Choose *More info → Run anyway*, or sign the build with your organisation's certificate.


## Privacy and security (GDPR)

- All data stays on the PC: configurations, project, logs and scans. There is no telemetry, no cloud service and no internet access.
- The program talks only to the devices you collect from (SSH), to SNMP/DNS/ICMP during scan and ping, and to its own window on `127.0.0.1`. The window is token-protected and accepts loopback connections only.
- Passwords for a job are held in memory only. Saved logins are never sent to the page. Passwords are masked in the collected output.
- **Local vault (quantum-safe at rest)**: saved logins, the stored running/startup-configs and the raw collect files are encrypted with AES-256-CBC + HMAC-SHA-512 using one random 256-bit key. Only symmetric cryptography is used, which is considered safe against quantum computers. The key is protected by Windows DPAPI (default) or, after you set a vault passphrase on the Credentials page, by the passphrase only (PBKDF2-HMAC-SHA-512, 310 000 rounds) – then no RSA-protected Windows key backup is involved. With a passphrase you unlock once per start; scheduled collects are skipped while locked. Older plain files and DPAPI logins are re-encrypted automatically.
- The app window uses its own Edge profile, with no sign-in, sync, online spell-check or translation.
- Collected configurations contain sensitive data (password hashes, SNMP communities). Treat exported projects and reports the same way.
- This repository contains **no customer data**. The files in `web/samples` are synthetic.

## Read-only guarantee

Only these command forms can ever be sent: `show …` (no pipes or redirects), `get system status | get switch … | get router info routing-table all`, `diagnose stp instance list`, paging-off for the session, and `enable`. Words such as `configure`, `write`, `copy`, `delete`, `reload`, `set`, `clear` and `execute` are blocked anywhere in a line. See `ReadOnlyGuard` in [`src/NETCOLLECT.cs`](src/NETCOLLECT.cs).

## Build

Every push to `main` is built by GitHub Actions on a Windows runner. The workflow publishes the release `v<VERSION>` with the installer and SHA-256 checksums.

To build locally on Windows:

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1          # needs Python 3 and Inno Setup 6
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -NoSetup # program + page only
```

| Folder | Content |
|---|---|
| `src/` | Windows program (C# 5, .NET Framework 4.x, no external dependencies): tray app, local web server, SSH collector (ConPTY + OpenSSH), scheduler, local AES-256 vault |
| `tools/gen_oui.py` | builds the MAC vendor table from the IEEE registry |
| `web/` | the interface: `parser.js` (vendor output parsers), `app*.js`, `index.src.html`, `build.py` builds one self-contained HTML file; `test.js` parser tests |
| `installer/` | Inno Setup script |
| `assets/` | logo and icon |

To release a new version, update `VERSION` and `App.Version` in `src/NETCOLLECT.cs`, then push to `main`.
