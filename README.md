# Disk Space Tracker

A compact Windows GUI to **track the free space of a drive in real time**, see what a task writes or frees (with its peak), copy the figures in your preferred unit, and **automate the measurement** with conditions: timers, commands, files, processes, registry entries, text files.

---

## ✨ Features

* 🕒 **Live tracking** of the free space of a fixed drive (C:, D:, …), refreshed every second, with a session timer.
* 🔻🔺 **Deltas**: **Current difference** since Start, **Added diff** and **Deleted diff** — the peak of the session while their **Max** box is ticked (the default), the current value otherwise.
* 📎 **One-click copy** in **Bytes / MB / GB** (tick **Copy unit** to append the unit).
* 🔁 **Unit Conversion** between B, KB, MB and GB.
* 📈 **Disk speeds**: read & write in MB/s, from the Windows performance counters.
* 🧰 **Automation**: four triggers (**Start / Pause / Resume / Reset**), each armed by its switch and fired by **All** or **Any** of its conditions.
* 💼 **Presets**: save and restore a whole automation setup, named right in the Presets menu.
* 🧾 **Logs & Report**: a log of every event, and a report with the values at each automatic action, ready to copy.
* 📚 **Built-in documentation** in English and French — guide, live examples and technical reference: the **?** button or **F1**.

---

## 📷 Screenshots

**Basic mode** — a 500 MB file was written, then deleted: the peak stays in *Added diff*.

<img width="535" height="275" alt="Disk Space Tracker, basic mode" src="docs/screenshot-main.png" />

**Auto mode** — a preset applied, Start and Pause armed, the log on the right.

<img width="835" height="531" alt="Disk Space Tracker, Auto panel and logs" src="docs/screenshot-auto.png" />

---

## 🤖 Automation (Auto ▿)

Each **trigger** fires once its conditions are met, only from the state it applies to, then disarms itself (or stays armed with **Loop**).

### Triggers

* **Start (if reset)** ▶️ starts a session
* **Pause (if started)** ⏸️ pauses it
* **Resume (if paused)** ▶️ resumes it
* **Reset** 🔄 ends it: clears the values and peaks, reads the free space again

### Conditions (per trigger)

* ⌛ **Wait time**: `HH:MM:SS`, `MM:SS` or seconds, with a live countdown.
* ▶️ **Execute, then wait closing**: runs an EXE, BAT/CMD, PS1, MSI, shortcut or any command line, and waits for it to exit.
* 📄 **File exist** / 🔒 **File locked**: a path, wildcards allowed (`C:\Logs\*.log`).
* 🧠 **Process exist**: a name (wildcards allowed) or a process ID.
* 🧱 **Registry entry**: a key, with an optional **Value** and/or **Data** (exact or wildcard; numbers in decimal, binary as `01-AF-3C`, case ignored).
* 📝 **Analyze text file**: picks lines (`-1` last line, `5:10`, `any`…) and compares them with a text:
  `=` / `!=` (a selected line equals it / *no* selected line equals it), `*` / `!*` (contains / *none* contains), `Starts`, `Ends`; case ignored. Reads UTF-8 and UTF-16 (with BOM); in ANSI files, plain ASCII only.

### After-actions

* 🔁 **Loop**: stays armed after firing (periodic checks).
* 🔔 **Bip**: plays `%WINDIR%\Media\notify.wav`.
* ♻️ **Restart** (Reset tab only): starts a new session right after the reset.

---

## 💾 Presets

* Open the **Presets ▾** menu (top right of the Auto tabs).
* **Save current…** turns into a name box: type a name, press **Enter**. An existing name shows **Overwrite**.
* **Click a preset** to apply it: its triggers are armed at once (an *Execute* condition may run its command right away — apply only presets you trust).
* **Delete**: hover a preset, click its **✕**, then the red **Delete**.
* Presets are stored in `presets.json`, next to the executable.

---

## 📦 Installation

No installation required — it is a single self-contained file (no .NET runtime needed), signed by Leo Antonin Gillet.

**➡️ [Download Disk_Space_Tracker.exe](https://github.com/Freenitial/Disk_Space_Tracker/releases/latest/download/Disk_Space_Tracker.exe)**

Then just double-click to open. No administrator rights needed.

---

## 🚀 Quick start

1. Launch the app and pick your **drive** (e.g. `C:`).
2. Click **Start**. Watch **Current free space** and **Current difference** update every second.
3. Use the **Copy** buttons to copy a delta in your preferred unit (tick **Copy unit** to append `Bytes`, `MB` or `GB`).
4. Click **Report** at any time for a formatted summary.
5. Open **Auto ▿** to arm triggers, add conditions and save a **preset**.

---

## 📚 Documentation

The **?** button of the title bar (or **F1**) opens the full documentation in your browser, in English or French: a guide with live examples, then a technical reference that describes how it works (sampling, conditions, automation engine, files written, security). It ships inside the executable and works offline; its source is [docs/help.html](docs/help.html).

---

## 🔧 Build from source (optional)

Most users don't need this — just download the executable above. To compile it yourself, see **[BUILD.md](https://github.com/Freenitial/Disk_Space_Tracker/blob/main/BUILD.md)**.

---

## 🧰 Requirements

* Windows 10 (1809 or later) or 11, 64-bit
* Fixed drives only (internal disks and most external hard disks; not USB sticks, network or optical drives).
* For disk speeds: the Windows performance counters (LogicalDisk) must be enabled.
