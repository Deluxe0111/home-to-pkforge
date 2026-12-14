# HOME to PKForge

**Move your own Pokémon HOME collection into PKForge's offline Bank without losing your box organisation.**

An offline batch converter for decrypted Pokémon HOME v4 files (`.ph4`) produced by [HOME Live Plugin](https://github.com/Manu098vm/HOME-Live-Plugin). It uses [PKHeX.Core](https://github.com/kwsch/PKHeX) to export game-specific Pokémon files, then arranges them for [PKForge](https://github.com/sofianeelhor/PKForge)'s folder synchronisation feature.

## Why I built this

I wanted to keep my Pokémon collection locally without relying on Pokémon HOME to access it, and to move it into PKForge without having to reorganise every box manually. I built this converter to make that migration straightforward and successfully imported my own 200-box collection into PKForge.

**Status:** v0.2.1 supports up to 300 boxes (9,000 Pokémon). The original 200-box migration has been tested in practice; the expanded capacity has not yet been tested with a full 300-box collection. No personal Pokémon data or PKHeX binaries are included.

## Features

- Processes up to 300 numbered HOME boxes (9,000 Pokémon), retaining box membership and numbers.
- Exports existing game-specific data as `.pk8`, `.pk9`, `.pa8`, `.pa9`, `.pb8` or `.pb7`.
- Prioritises existing Gigantamax data, then Alpha data, then PKHeX's preferred original/fallback game data.
- Checks core Pokémon identity, shiny status, HOME tracker where supported, and output checksum; reports warnings and failed conversions in `report.csv`.
- Does not generate replacement Pokémon, automatically edit legality, deduplicate source Pokémon, or modify the original dump.
- Runs locally; no account credentials, network connection to a Switch, or Nintendo login required for conversion.

## Requirements

- Windows PowerShell and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
- [PKHeX source tag 26.10.18](https://github.com/kwsch/PKHeX/tree/26.10.18), not just the executable.
- A decrypted HOME v4 dump with numbered `Box 001`, `Box 002`, etc. directories. The [HOME Live Plugin 4.1.0](https://github.com/Manu098vm/HOME-Live-Plugin/releases/tag/4.1.0) can create these; obtain your own data using its instructions. Using modified hardware with Nintendo online services can carry account or console restrictions.
- A PKForge build with **PKForge folder** synchronisation support.

## Quick start

Download or clone this repository and extract it if necessary. Download the PKHeX source ZIP for the supported tag, or use Git:

```powershell
winget install Microsoft.DotNet.SDK.10
cd "$HOME\Downloads"
git clone --branch 26.10.18 --depth 1 https://github.com/kwsch/PKHeX.git PKHeX-26.10.18
```

From the converter directory, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Convert.ps1
```

The launcher asks for the PKHeX source directory and the parent directory of the HOME dump. It creates a new timestamped output directory next to the dump. You can also pass paths explicitly:

```powershell
.\Convert.ps1 -PKHeXSource "C:\Tools\PKHeX-26.10.18" -DumpFolder "C:\Backups\HOME" -OutputFolder "C:\Backups\PKForge-Migration"
```

The launcher builds the converter against your local PKHeX source; no precompiled PKHeX dependency is distributed. Output must be a new directory outside the input. Exit codes: `0` all input records exported; `1` one or more records failed; `2` invalid invocation/input/output. Check `report.csv` even if the command succeeds.

## Input and output

```text
HOME/
  Box 001/
    0001 - Bulbasaur <id>.ph4
    0001 - Bulbasaur <id>.eh4
  Box 002/
    ...
  Box 300/

PKForge-Migration/
  report.csv
  PKForge/
    Bank/
      01 - Box 1/
        001 - Bulbasaur.pa9
      02 - Box 2/
        ...
      300 - Box 300/
```

The example output format depends on each Pokémon's existing side data. Encrypted `.eh4` files are ignored to avoid importing a second copy of the same record. Each box is sorted by source filename and assigned slots 1–30. Failed conversions leave their assigned slot vacant.

## Import into PKForge

1. Back up your current Bank and your original HOME dump. First test a small copy of two or three numbered boxes.
2. For the full migration, use an empty PKForge Bank. Do not import the full set over a nonempty test Bank or replace an existing live sync folder.
3. Copy the generated **PKForge** directory to accessible storage on your device.
4. Open **Settings → Games and folders → PKForge folder** in PKForge. Choose the generated directory containing `Bank`, not `Bank` itself. Select **Sync now** if needed.
5. Compare imported counts and box membership with `report.csv` and review any errors or files left alone.

**Do not use Bank → Import → Folder of .pk files for this workflow:** that importer packs Pokémon into free slots rather than retaining the numbered layout. Folder sync is two-way. Back up data before linking or moving a sync folder.

## Limitations

| Item | Behaviour |
| --- | --- |
| Box numbers and membership | Preserved in an empty destination Bank |
| Exact slot positions and original gaps | Not available in the HOME dump; slots assigned in filename order |
| Original box names | Not recorded by the dump |
| Empty boxes | Output preserves empty source folders; PKForge may not create trailing empty boxes |
| Pokémon with several game data blocks | One existing format is exported; keep raw files for the other blocks |
| HOME-only metadata and Champions data | May not fit into an exported game-specific file |
| Pokémon without supported existing game data | Reported as failed; no replacement is fabricated |
| Legality | No guarantee of legality in any target game or online service |

Always retain your original raw HOME dump, converted files, and a separate PKForge backup. Do not use the tool to misrepresent modified Pokémon to others.

## Development

`Program.cs` contains the converter; `Convert.ps1` validates paths and the PKHeX version, builds, and runs it. The project expects `PKHeXCoreProject` to be the full path to `PKHeX.Core.csproj` in the supported checkout.

```powershell
dotnet build .\HomeToPKForge.csproj -c Release "-p:PKHeXCoreProject=C:\Tools\PKHeX-26.10.18\PKHeX.Core\PKHeX.Core.csproj"
```

GitHub Actions provides a compile check for the pinned dependency. No automated end-to-end Android import test is included. When reporting issues, provide version numbers, a redacted error message, and reproduction steps; do not upload personal Pokémon files or reports containing identifying data.

## Credits and licence

- [PKHeX](https://github.com/kwsch/PKHeX) — Pokémon parsing and format conversion.
- [HOME Live Plugin](https://github.com/Manu098vm/HOME-Live-Plugin) — source of the supported dump format.
- [PKForge](https://github.com/sofianeelhor/PKForge) — offline Bank and [folder placement implementation](https://github.com/sofianeelhor/PKForge/blob/main/src/PKForge.Infrastructure/MirrorSources.cs).

This converter is distributed under GPL-3.0-or-later, consistent with PKHeX.Core's licence. It is an independent tool and is not affiliated with Nintendo, The Pokémon Company, PKHeX, HOME Live Plugin or PKForge.
