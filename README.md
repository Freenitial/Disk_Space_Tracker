# Disk Space Tracker

A compact Windows GUI to **track free disk space in real time**, show deltas (added / deleted), copy values in your preferred unit, and even **automate actions** based on flexible conditions (files, processes, registry, timers, text files).

---

## ✨ Features

* 🕒 **Live tracking** of free space on any local drive (C:, D:, …) with a running timer.
* 🔻🔺 **Delta view**: current difference, **Diff Added** and **Diff Deleted** since start.
* 📎 **One-click copy** in **Bytes / MB / GB** (optional “Copy unit” suffix).
* 📈 **Disk speeds** (MB/s): read & write via performance counters (when available).
* 🧰 **Automation mode** with triggers (**Start / Pause / Resume / Reset**) under conditions.
* 💼 **Presets**: save/load complete automation configurations from JSON.
* 🧾 **Logs & Report**: sidebar log grid + report window you can copy.
* 📚 **Built-in documentation** in English and French: the **?** button or **F1**.

---

## 📷 ScreenShots 

**Basic mode**:

<img width="535" height="275" alt="Disk Space Tracker, basic mode" src="docs/screenshot-main.png" />

**Auto mode**:

<img width="835" height="531" alt="Disk Space Tracker, Auto panel and logs" src="docs/screenshot-auto.png" />

---

## 🤖 Automation mode (Auto ▿)

Automation lets you fire an app action when its **conditions** are met. 

Each **Trigger** below can be armed and validated by **All** or **Any** of its conditions:

### Triggers

* **Start (if reset)** ▶️ starts tracking
* **Pause (if started)** ⏸️ pauses
* **Resume (if paused)** ▶️ resumes
* **Reset** 🔄 stops, clears peaks, re-reads current free space

### Conditions (per trigger)

* ⌛ **Wait time**: count down HH:MM:SS before the trigger can fire (shows an inline countdown).
* ▶️ **Execute, then wait closing**: runs an EXE, BAT/CMD, PS1, MSI, shortcut or any command line, then waits for it to exit.
* 📄 **File exist**: path (supports wildcards).
* 🔒 **File locked**: path (supports wildcards).
* 🧠 **Process exist**: by name (wildcards allowed) or PID.
* 🧱 **Registry entry**: hive/key with optional **Value** and/or **Data** (exact or wildcard).
* 📝 **Text file**: select line(s) by number/range/negative index (`-1` last line, `5:10`, `any`) and compare:

  * `=` equal, `!=` not equal, `*` contains, `!*` not contains, `starts`, `ends` (case-insensitive).
  * Reads UTF-8 and UTF-16 text; when only last lines are targeted, just the end of a UTF-8 file is read.

### After-actions

* 🔁 **Loop**: re-arm trigger automatically (good for periodic checks).
* 🔔 **Bip**: play a notification sound.
* ♻️ **Restart (Reset only)**: auto-start tracking again right after Reset.

---

## 💾 Presets

* Click the **“Presets”** dropdown (top-right in Auto).
* **Save current...** stores the full Auto state (triggers, conditions, After-actions) as JSON in
  `presets.json` next to the executable.
* **Click a preset** to instantly restore your automation layout.
* **Delete** a preset: hover it and click the **✕** that appears on its right edge.

---

## 📦 Installation

No installation required — it is a single self-contained file (no .NET runtime needed), signed by Leo Antonin Gillet.

**➡️ [Download Disk_Space_Tracker.exe](https://github.com/Freenitial/Disk_Space_Tracker/releases/latest/download/Disk_Space_Tracker.exe)**

Then just double-click to open.

---

## 🔧 Build from source (optional)

Most users don’t need this — just download the executable above. If you’d rather compile it
yourself, see **[BUILD.md](https://github.com/Freenitial/Disk_Space_Tracker/blob/main/BUILD.md)**.

---

## 🚀 Quick start

1. Launch the app and pick your **drive** (e.g., `C:`).
2. Click **Start**. Watch **Current free** and **Current difference** update each second.
3. Use **Copy** buttons to copy deltas in your preferred unit (toggle **Copy unit** to append “MB/GB”).
4. Click **Report** anytime to view a formatted summary.
5. Explore **Auto ▿** to arm triggers, add conditions, and save a **Preset**.

---

## 📚 Documentation

The **?** button of the title bar (or **F1**) opens the full documentation in your browser, in English
or French: a guide, then a technical reference that describes every mechanism (sampling, conditions,
automation engine, files written, security). It ships inside the executable and works offline; its
source is [docs/help.html](docs/help.html).

---

## 🧰 Requirements

* Windows 10 (1809 or later) or 11, 64-bit
* For disk speed: **Performance Counters** (LogicalDisk) must be enabled.

---

## ⚠️ Notes & Limitations

* The **Max** checkboxes next to “Added” and “Deleted” (ticked by default) keep the **peak** of the session; untick one to see the current value instead.
* Registry checks compare **strings** (byte arrays shown as hex, multi-strings joined by commas).
